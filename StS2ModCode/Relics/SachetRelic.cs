using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat; // CombatSide
using MegaCrit.Sts2.Core.Commands;          // CreatureCmd / PlayerCmd / CardPileCmd
using MegaCrit.Sts2.Core.Entities.Cards;    // CardPlay / CardType / CardKeyword / PileType
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.ValueProps; // ValueProp / IsPoweredAttack()
using MegaCrit.Sts2.Core.Entities.Relics;    // RelicRarity
using MegaCrit.Sts2.Core.Entities.RestSite;  // RestSiteOption
using MegaCrit.Sts2.Core.GameActions.Multiplayer; // PlayerChoiceContext / ThrowingPlayerChoiceContext
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;             // ModelDb / ModelId
using MegaCrit.Sts2.Core.Models.Cards;       // Slimed
using MegaCrit.Sts2.Core.MonsterMoves.Intents; // IntentType
using MegaCrit.Sts2.Core.Rewards;            // CardRemovalReward
using MegaCrit.Sts2.Core.Rooms;              // CombatRoom
using StS2Mod.StS2ModCode.Powers;            // PlaguePower
using StS2Mod.StS2ModCode.Spices;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 香囊系遗物基类（神秘香囊/奇异香囊共用）。
/// 型号差异只有两个抽象点：档位（SachetGrade → 香料按其给值）与槽数（SlotCount）。
///
/// 职责（全部收拢在此）：
/// - Starter 稀有度；CanonicalVars 提供 SpiceLinesVar（描述动态行）；
/// - BeforeCombatStart：清击杀账本/回合计数，委托开战即时效果并登记回合触发；
/// - AfterPlayerTurnStart：自己的回合序计数，命中已登记的"第 N 回合"香料并触发一次；
/// - AfterDeath：敌怪死亡记账（供掉落表判定）；
/// - AfterCombatVictory：战后金币效果 + 按击杀/遭遇表发放香料（奖励画面条目或直入收藏）；
/// - TryModifyRestSiteOptions：休息处"调香"选项。
/// 香料数值/效果一律在香料侧定义；本类只做分发，不写任何数值。
/// </summary>
public abstract class SachetRelic : StS2Relic, ISachetModel
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    /// <summary>档位型号（香料据此给值）。</summary>
    public abstract SachetGrade Grade { get; }

    /// <summary>本型号基础槽数：神秘 3 / 奇异 4（不含外部扩展）。</summary>
    public abstract int BaseSlotCount { get; }

    /// <summary>
    /// 实际槽数 = 基础槽数 + 外部槽位加成（<see cref="SpiceInterop.GetSlotBonus"/>）。
    /// provider 是只读纯函数（通常读遗物），两端结果一致；典范实例 Owner 为空 → 等于基础槽数。
    /// </summary>
    public int SlotCount => BaseSlotCount + SpiceInterop.GetSlotBonus(Owner);

    // ---- 本场战斗状态（BeforeCombatStart 清零，不写档） ----
    private int _ownTurns;
    private readonly List<(ModelId GateId, TurnEffect Effect, bool SkipEquipGate)> _pending = new();
    private readonly HashSet<ModelId> _killedThisCombat = new();

    /// <summary>本场实际生效的药材（复制型已解析为右侧药材；BeforeCombatStart 重建）。</summary>
    private List<SpiceLoadout.ActiveSpice> _active = new();

    // 形态四（灵魂之眼：首张攻击牌 ×2）——PenNib 同构：BeforeCardPlayed 武装 / ModifyDamage 翻倍 / AfterCardPlayed 解除
    private bool _firstAttackDouble;
    private bool _eyeReady;
    private CardModel? _eyeCard;

    // 形态五（灵质：第 3 张能力牌额外重放一次）——EchoForm/Duplication 同构：ModifyCardPlayCount +N。
    // 用层数而不是 bool：千足虫浆液复制灵质时，每多一件活动灵质就多一次额外重放。
    private int _thirdPowerReplayStacks;
    private int _powerPlays;

    /// <summary>描述动态行（每槽一行"香料名：效果"）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new SpiceLinesVar()
    ];

    /// <summary>
    /// 战斗开始：清场后逐槽 委托开战即时效果 / 登记回合触发（按 spiceId，防换槽错位）。
    /// </summary>
    public override async Task BeforeCombatStart()
    {
        _ownTurns = 0;
        _pending.Clear();
        _killedThisCombat.Clear();
        _active.Clear();
        _firstAttackDouble = false;
        _thirdPowerReplayStacks = 0;

        // 香料是瘟疫医生专属系统：异常路径下香囊落到别的角色头上时，整件遗物保持惰性（见 SpiceAccess）。
        if (!SpiceAccess.IsPlagueDoctor(Owner))
            return;

        Flash();

        // 活动列表：复制型（千足虫浆液）已解析为右侧相邻药材；后续所有钩子都读这一份。
        _active = SpiceLoadout.ResolveActive(Owner, SlotCount, Grade);

        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            SpiceModel spice = entry.Model;

            // 门控汇总（形态四/五）与档位无关的香料也按装备逐件开启
            if (spice.WantsFirstAttackDouble(Grade))
                _firstAttackDouble = true;
            if (spice.WantsThirdPowerReplay(Grade))
                _thirdPowerReplayStacks++;

            try
            {
                if (spice.GetCombatStartEffect(Grade) is { } instant)
                    await SpiceEffectRunner.RunInstantAsync(Owner, instant);

                if (spice.GetCombatStartBlockEffect(Grade) is { } blk)
                    await SpiceEffectRunner.RunInstantBlockAsync(Owner, blk);

                if (spice.GetCombatStartDamageEffect(Grade) is { } dmg)
                    await SpiceEffectRunner.RunInstantDamageAsync(Owner, dmg);

                if (spice.GetCombatStartMaxHpEffect(Grade) is { } maxHp)
                    await SpiceEffectRunner.RunInstantMaxHpAsync(Owner, maxHp);

                if (spice.GetTurnEffect(Grade) is { } turn)
                    _pending.Add((entry.GateId, turn, entry.SkipEquipGate));
            }
            catch (Exception e)
            {
                // 单个香料失败只记录并跳过，绝不卡死战斗流程
                GD.PushError($"[StS2Mod] 香料开战效果异常 ({spice.TitleLocKey}): {e}");
            }
        }

        // 每场一次性形态状态
        _eyeReady = _firstAttackDouble;
        _eyeCard = null;
        _powerPlays = 0;
    }

    /// <summary>
    /// 每个阶段开始时获得 1 次免费调香。按 CurrentActIndex 幂等（读档/重复 EnterAct 不会重复发）。
    /// 欧洛巴斯升级版 RefinedRemedy 继承同一基类与玩家级计数器，自然同效果。
    /// </summary>
    public override Task AfterActEntered()
    {
        if (SpiceAccess.IsPlagueDoctor(Owner))
            SpiceLoadout.GrantActFreeBlend(Owner, Owner.RunState.CurrentActIndex);
        return Task.CompletedTask;
    }

    // ============ 形态四：首张攻击牌 ×2（灵魂之眼，PenNib 结构） ============

    /// <summary>第一张己方攻击牌打出前武装本张（每场一次）。</summary>
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (_eyeReady && cardPlay.Card.Owner == Owner && cardPlay.Card.Type == CardType.Attack)
        {
            _eyeReady = false;
            _eyeCard = cardPlay.Card;
        }
        return Task.CompletedTask;
    }

    //beta(0.111):ModifyDamageMultiplicative 带 CardPlay 第 6 参。
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (_eyeCard == null || cardSource == null)
            return 1m;
        if (dealer != Owner.Creature && dealer != Owner.Osty)
            return 1m;
        if (!props.IsPoweredAttack())
            return 1m;
        return cardSource == _eyeCard ? 2m : 1m;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_eyeCard != null && cardPlay.Card == _eyeCard)
            _eyeCard = null; // 解除：本 play 结束即不再翻倍

        if (_thirdPowerReplayStacks > 0 && cardPlay.Card.Owner == Owner
            && cardPlay.Card.Type == CardType.Power && cardPlay.IsFirstInSeries)
        {
            _powerPlays++; // 重放副本(PlayIndex>0)不计，防第三张数成第四张
        }

        // 第二批：每打出一张技能牌（感染四面体）
        if (cardPlay.Card.Owner != Owner || cardPlay.Card.Type != CardType.Skill || !cardPlay.IsFirstInSeries)
            return;

        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetSkillPlayedEffect(Grade) is not { } effect)
                continue;
            try
            {
                await SpiceEffectRunner.RunPowerAsync(Owner, effect.Target, effect.PowerId, effect.Stacks);
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料技能牌效果异常 ({entry.Model.TitleLocKey}): {e}");
            }
        }
    }

    /// <summary>
    /// 第二批：每抽到一张状态牌（蜂巢）——获得格挡并给该牌添加虚无。
    /// 注意抽牌钩子只在 CardPileCmd.Draw 里广播；开局手牌也算。
    /// </summary>
    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card.Owner != Owner || card.Type != CardType.Status)
            return;

        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetStatusDrawEffect(Grade) is not { } effect)
                continue;
            try
            {
                if (effect.Block > 0m)
                    await CreatureCmd.GainBlock(Owner.Creature, effect.Block, ValueProp.Unpowered, null);

                if (effect.AddEthereal && !card.Keywords.Contains(CardKeyword.Ethereal))
                    CardCmd.ApplyKeyword(card, CardKeyword.Ethereal);
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料抽状态牌效果异常 ({entry.Model.TitleLocKey}): {e}");
            }
        }
    }

    // ============ 形态五：第 3 张能力牌额外重放一次（灵质，EchoForm 结构） ============

    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (_thirdPowerReplayStacks <= 0 || card.Owner != Owner || card.Type != CardType.Power)
            return playCount;
        // 每件活动灵质（含千足虫浆液复制出来的）各追加一次重放。
        return _powerPlays == 2 ? playCount + _thirdPowerReplayStacks : playCount;
    }

    /// <summary>
    /// 玩家回合序：只数自己的回合（多人自过滤）；命中"第 N 回合"香料则触发一次并从表移除。
    /// </summary>
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner)
            return;
        _ownTurns++;

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            (ModelId gateId, TurnEffect effect, bool skipEquipGate) = _pending[i];
            if (effect.TurnNumber != _ownTurns)
                continue;
            _pending.RemoveAt(i);

            // 触发前校验该香料仍在装备中（卸下后不再触发）；复制型校验复制品自身槽位。
            // 外部贡献条目（如贤者之石复制的未装备药材）本就不在装备表里，跳过此闸。
            SpiceLoadout loadout = SpiceLoadout.Get(Owner);
            if (!skipEquipGate && !loadout.Equipped.Contains(gateId))
                continue;

            try
            {
                await SpiceEffectRunner.RunTurnAsync(Owner, effect);
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料回合效果异常 ({gateId.Entry}): {e}");
            }
        }

        // 第二批：每回合开始重复触发（硬化外壳 / 按攻击意图给格挡）
        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetRecurringTurnEffect(Grade) is not { } effect)
                continue;
            try
            {
                switch (effect.Kind)
                {
                    case RecurringTurnKind.PowerSelf when effect.PowerId is { } powerId:
                        await SpiceEffectRunner.RunPowerAsync(Owner, SpiceEffectTarget.Self, powerId, effect.Amount);
                        break;

                    case RecurringTurnKind.BlockPerAttackingEnemy:
                        if (Owner.Creature.CombatState is not { } combat)
                            break;
                        //只认 IntentType.Attack，不含 DeathBlow（自爆招式不算普通攻击意图）。
                        int attackers = combat.Enemies.Count(e => e.IsAlive
                            && e.Monster?.NextMove?.Intents.Any(intent => intent.IntentType == IntentType.Attack) == true);
                        if (attackers > 0)
                            await CreatureCmd.GainBlock(Owner.Creature, effect.Amount * attackers,
                                ValueProp.Unpowered, null);
                        break;
                }
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料每回合效果异常 ({entry.Model.TitleLocKey}): {e}");
            }
        }

        // 第二批：每场战斗第一回合（史莱姆粘液）
        if (player.PlayerCombatState?.TurnNumber != 1)
            return;
        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetFirstTurnEffect(Grade) is not { } effect)
                continue;
            try
            {
                if (effect.Energy > 0m)
                    await PlayerCmd.GainEnergy(effect.Energy, Owner);
                if (effect.SlimedCards > 0)
                    await CardPileCmd.AddToCombatAndPreview<Slimed>(Owner.Creature, PileType.Draw,
                        effect.SlimedCards, Owner, CardPilePosition.Random);
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料首回合效果异常 ({entry.Model.TitleLocKey}): {e}");
            }
        }
    }

    /// <summary>
    /// 击杀记账：敌怪死亡（未被阻止移除）记规范 ModelId，去重；逃脱/己方不算。
    /// 第二批追加「寄生虫」：非爪牙、真死、死亡瞬间疫病≥10 时给主人回血。
    /// </summary>
    internal async Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        if (!wasRemovalPrevented && creature.Side == CombatSide.Enemy && creature.Monster != null)
            _killedThisCombat.Add(creature.Monster.Id);

        if (wasRemovalPrevented || creature.Side != CombatSide.Enemy)
            return;
        //爪牙不触发（同收集组织口径）。
        if (creature.IsSecondaryEnemy)
            return;
        //「真死」才算：千足虫分段等会接回去复活的死亡不触发。
        if (!creature.Powers.All(power => power.ShouldOwnerDeathTriggerFatal()))
            return;
        //死亡瞬间疫病层数（AfterDeath 广播在 RemoveAllPowersAfterDeath 之前）。
        if (creature.GetPower<PlaguePower>() is not { } plague || plague.Amount < 10)
            return;
        if (Owner.Creature.IsDead)
            return;

        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetEnemyDeathEffect(Grade) is not { } effect || effect.Heal <= 0m)
                continue;
            try
            {
                await CreatureCmd.Heal(Owner.Creature, effect.Heal);
            }
            catch (Exception e)
            {
                GD.PushError($"[StS2Mod] 香料敌人死亡效果异常 ({entry.Model.TitleLocKey}): {e}");
            }
        }
    }

    /// <summary>
    /// 胜利结算：战后金币效果 + 击杀/遭遇掉落发放。
    /// 掉落 100%（已拥有去重）：最终幕 Boss（无奖励屏）直入收藏，其余经 SpiceDropReward 进奖励画面。
    /// </summary>
    public override async Task AfterCombatVictory(CombatRoom room)
    {
        // 同上：非瘟疫医生不发香料（战后金币效果也一并不生效）。
        if (!SpiceAccess.IsPlagueDoctor(Owner))
            return;

        SpiceLoadout loadout = SpiceLoadout.Get(Owner);

        // 1) 战后效果（金币）：走 _active，复制型会再执行一次右侧药材的战后金币。
        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.GetPostCombatEffect(Grade) is { } post)
                await SpiceEffectRunner.RunPostAsync(Owner, post);
        }

        // 实际装备快照（只取前 SlotCount 格；生命周期按实际 id 处理，不复制）。
        List<ModelId> equipped = new();
        for (int slot = 0; slot < SlotCount && slot < loadout.Equipped.Count; slot++)
        {
            if (loadout.Equipped[slot] is { } id && !equipped.Contains(id))
                equipped.Add(id);
        }

        // 2) 战后删牌（罐装活雾）：原生奖励路径；复制型同样多一次。
        foreach (SpiceLoadout.ActiveSpice entry in _active)
        {
            if (entry.Model.WantsCardRemovalAfterCombat(Grade))
                room.AddExtraReward(Owner, new CardRemovalReward(Owner));
        }

        // 3) 战后消失（蛮兽尾 / 罐装活雾 / 黄金藤壶）。
        foreach (ModelId id in equipped)
        {
            if (ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice || !spice.AppliesToGrade(Grade))
                continue;
            if (spice.DisappearsAfterCombat(Grade))
                SpiceLoadout.RemoveOwned(Owner, id);
        }

        // 4) 战后变化（闪光果 → 闪光果核；累计场数按药材 Entry 持久化）。
        foreach (ModelId id in equipped)
        {
            if (ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice || !spice.AppliesToGrade(Grade))
                continue;
            if (spice.GetTransformAfterCombat(Grade) is not { } transform)
                continue;
            if (SpiceLoadout.IncrementCounter(Owner, id) >= transform.Combats)
                SpiceLoadout.ReplaceOwned(Owner, id, transform.Next);
        }

        // 5) 掉落发放（遭遇 id 供"帝皇蟹/同族小队"类判定）
        string? encounterEntry = room.Encounter?.CanonicalInstance.Id.Entry;
        bool finalBossRoom = room.RoomType == RoomType.Boss
            && Owner.RunState.CurrentActIndex >= Owner.RunState.Acts.Count - 1;

        foreach (ModelId spiceId in SpiceDropCatalog.ForVictory(_killedThisCombat, encounterEntry))
        {
            if (loadout.Owned.Contains(spiceId))
                continue; // 已拥有不重复掉

            if (finalBossRoom)
            {
                // 最终幕 Boss 无奖励屏：直接入收藏（各端同序确定性执行）
                SpiceLoadout.AddOwned(Owner, spiceId);
            }
            else
            {
                room.AddExtraReward(Owner, new SpiceDropReward(Owner) { SpiceId = spiceId });
            }
        }
    }

    /// <summary>
    /// 持有本香囊（含由神秘香囊升级而来的奇异香囊）时，休息处追加"调香"选项：
    /// 打开弹层安装/替换/卸下香料（点击即消耗，见 Spices.BlendRestSiteOption）。
    /// </summary>
    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner)
            return false;
        // 同上：非瘟疫医生即使持有香囊也不给调香入口。
        if (!SpiceAccess.IsPlagueDoctor(player))
            return false;
        SpiceLoadout dbg = SpiceLoadout.Get(Owner);
        GD.Print($"[StS2Mod][spice-debug] TryModifyRestSiteOptions ownerNetId={Owner.NetId} ownerHash={Owner.GetHashCode()} " +
                 $"owned={dbg.Owned.Count} equipped={dbg.Equipped.Count(e => e != null)}");

        //迁移兜底：旧存档在本幕开始时还没有免费调香字段；首次进休息处补发本幕的 1 次（幂等）。
        SpiceLoadout.GrantActFreeBlend(player, player.RunState.CurrentActIndex);

        options.Add(new BlendRestSiteOption(player));
        return true;
    }
}
