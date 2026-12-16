using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils; // Pool 特性
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Character;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 学者**所有**卡牌的共同基类：卡图路径 + 卡池归属 + 攻击起手式 + **法术/枯竭/守藏**三条通用规则
/// （`#if BETA` 的版本差异只收在这里，与盗贼/吟游/圣骑士同一纪律）。
///
/// 卡图规格：卡面图与大图均为 25:19 横图（1000x760；500x380 也可，会被缩放）。
/// 路径约定：<c>ScholarMod/images/card_portraits/{卡牌名小写}.png</c>，
/// 大图在 <c>big/</c> 下——文件名取自卡牌 Id 的 Entry（自动转小写）。
/// 还没有卡图时 StringExtensions 会打日志并回退占位图 card.png / big/card.png。
///
/// ## 法术（Spell）
/// 带 <see cref="ScholarKeywords.Spell"/> 的牌**可以透支能量打出**：
///   · **透支机制不改写费用**——卡面显示的就是**真实费用**（`GetWithModifiers(All)`：
///     基础费用 + 一切本地/全局减费改费，被降到 0 就显示 0，照常标色）；
///   · 能量不足时由 <c>Patches/SpellOverdraftPatch</c> 在
///     `PlayerCombatState.HasEnoughResourcesFor` 里清掉 `EnergyCostTooHigh`，于是卡牌照常高亮
///     成"可打出"——玩家用「真实费用 − 现有能量」就能算出会吃几层枯竭；
///   · 出牌前（资源校验那一刻）快照能量与费用，结算后把差额换成等量
///     <see cref="DepletionPower"/> 层数（<see cref="AfterCardPlayed"/>）；
///   · <see cref="IsPlayable"/> 在枯竭 ≥1 时直接禁掉法术牌。
///
/// ## 守藏（Hoard）
/// 带守藏的牌自带保留；每被保留一次，<see cref="BeforeFlush"/> 调一次
/// <see cref="OnHoardRetainedAsync"/>。子类只覆写那个方法即可。
///
/// `[Pool]` 的 `AttributeUsage(Inherited = true)`：子类自动继承本池；token 牌在派生类上
/// **重新标一个 `[Pool]` 即可覆盖**（实测 `GetCustomAttribute` 只返回最派生那条）。
/// </summary>
[Pool(typeof(ScholarCardPool))]
public abstract class ScholarCard(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true)
    : CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();

    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override string BetaPortraitPath =>
        $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    /// <summary>这张牌是不是法术。</summary>
    protected bool IsSpell => Keywords.Contains(ScholarKeywords.Spell);

    /// <summary>这张牌是不是法术（供补丁读取，<see cref="IsSpell"/> 的公开别名）。</summary>
    public bool IsSpellCard => IsSpell;

    /// <summary>
    /// 打出这张牌是否需要**透支**：是法术、没被枯竭锁住、且真实费用高于当前能量。
    /// 手牌 UI 用它把卡框染成紫色（见 <c>Patches/ScholarCardVisualsPatch</c>）。
    /// 判据统一在 <see cref="SpellRules.NeedsOverdraft"/>——抄录给本体卡挂法术词条时同一条口径。
    /// </summary>
    public bool NeedsOverdraft => SpellRules.NeedsOverdraft(this);

    /// <summary>这张牌是不是守藏牌。</summary>
    protected bool IsHoard => Keywords.Contains(ScholarKeywords.Hoard);

    /// <summary>
    /// 这张牌的**费用受智慧影响**（炎爆术）：费用 = 印刷费用 − 智慧，最低 0。
    /// 除了在 <see cref="TryModifyEnergyCostInCombat"/> 里降价，卡面费用数字还要染蓝——
    /// 由 <c>Patches/WisdomCostColorPatch</c> 读这个标志。
    /// </summary>
    public virtual bool WisdomAffectsCost => false;

    protected static decimal WisdomOf(CardModel card) => SpellWisdom.Total(card);

    /// <summary>
    /// **所有法术牌统一挂「枯竭」的 hover**：卡面写了法术，玩家就能直接看到枯竭是什么，
    /// 不用去百科查（透支是这套机制里唯一有代价的一环，必须一眼可查）。
    ///
    /// ⚠️ 子类若要加自己的 hover，别直接写 `protected override ExtraHoverTips => [...]`（会把这条覆盖掉），
    /// 用 `base.ExtraHoverTips.Concat([...])` 合并。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        IsSpell
            ? [HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)]
            : [];

    // ───────────────────────── 法术：透支 ─────────────────────────
    // **不改写费用**：卡面走引擎原本的"真实费用"（基础 + 所有减费改费，降到 0 就显示 0），
    // 透支只是"钱不够也能打"的许可。能否打出改由补丁在资源校验那一层放行：
    // `Patches/SpellOverdraftPatch` 在 `PlayerCombatState.HasEnoughResourcesFor` 的
    // postfix 里清掉 `EnergyCostTooHigh` 这一位，于是出牌高亮/费用颜色都按"可打出"走，
    // 而费用数字与配色规则本身保持原样。

    /// <summary>出牌前的能量（由补丁在资源校验时写入）；-1 = 没有可用记录。</summary>
    private int _energyBeforeSpend = -1;

    /// <summary>出牌前的实际费用（同上，随能量一起快照，避免"打出即过期"的本地减费被算丢）。</summary>
    private int _costAtPlay = -1;

    /// <summary>
    /// 快照是否已被**出牌瞬间**（`SpendResources` 前缀）锁定。
    /// 锁定后，手牌 UI / 第三方 mod 再调 `HasEnoughResourcesFor` 也不许覆盖——扣完能量后的复查
    /// 会把快照写成"扣费后的能量"，导致凭空多算枯竭（2026-12-01 作者装「别结束回合」mod 后
    /// 3 能量打 2 费魔弹术反而得 1 层枯竭：扣完剩 1，复查把快照覆盖成 1，差额算成 2−1）。
    /// </summary>
    private bool _spendSnapshotLocked;

    /// <summary>
    /// 手牌 UI / 资源校验路径的快照。**未锁定才写**——它只用来给"出牌前"的最后一次检查留底，
    /// 真正的出手时刻由 <see cref="CaptureEnergyAtSpend"/> 锁定。
    /// </summary>
    internal void CaptureEnergyBeforeSpend()
    {
        if (!IsSpell || _spendSnapshotLocked) return;
        CaptureSnapshotCore();
    }

    /// <summary>
    /// **出牌瞬间**（`CardModel.SpendResources` 前缀，扣能量之前）的快照并锁定。
    /// 这是唯一能保证"出牌前能量"正确的点；之后直到 <see cref="AfterCardPlayed"/> 消费前，
    /// 其他任何 `HasEnoughResourcesFor` 复查都不许改它。
    /// </summary>
    internal void CaptureEnergyAtSpend()
    {
        if (!IsSpell) return;
        CaptureSnapshotCore();
        _spendSnapshotLocked = true;
    }

    private void CaptureSnapshotCore()
    {
        if (Owner?.PlayerCombatState is not { } playerState)
        {
            _energyBeforeSpend = -1;
            _costAtPlay = -1;
            return;
        }

        _energyBeforeSpend = playerState.Energy;
        _costAtPlay = Math.Max(0, EnergyCost.GetWithModifiers(CostModifiers.All));
    }

    /// <summary>
    /// 枯竭 ≥1 时法术牌不可打出（走 `UnplayableReason.BlockedByCardLogic`）。
    /// 典范模型（图鉴）没有 Owner，保持可打出的展示。
    /// </summary>
    protected override bool IsPlayable
    {
        get
        {
            if (!base.IsPlayable) return false;
            if (!IsSpell) return true;
            if (IgnoresDepletion) return true;
            return Owner?.Creature?.GetPower<DepletionPower>() is not { Amount: > 0 };
        }
    }

    /// <summary>
    /// 这张法术牌可以**无视枯竭**打出（奥术新星）。默认 false。
    /// 只影响"枯竭锁定"，透支结算照常。
    /// ⚠️ 必须是 public：`Patches/SpellKeywordPatches` 的 `CanPlay` 后置补丁要靠它
    /// 放行"无视枯竭"的牌（2026-11-29 作者报「有枯竭时奥术新星仍然无法使用」——
    /// 那条补丁按关键词一刀切，没看这个标志）。
    /// </summary>
    public virtual bool IgnoresDepletion => false;

    /// <summary>
    /// 出牌后的**枯竭结算**：
    ///   · 快照在资源校验那一刻写入（出牌前能量 + 真实费用）；
    ///   · 费用超过出牌前能量的差额 → 每点 1 层 <see cref="DepletionPower"/>；
    ///   · 只认**第一段**（重放不扣能量）；**自动打出一律跳过**（见下）。
    ///   （法力机制已于 2026-11-29 删除，法术现在只吃能量。）
    ///
    /// ⚠️ 「自动打出没有快照、自然免费」的旧假设是**错的**：卡面/手牌 UI 的 `CanPlay`
    /// 检查会调 `HasEnoughResourcesFor`，把当时的手牌快照写进这张牌；牌被弃掉、洗回抽牌堆后
    /// 再被「全知形态」自动打出时，旧快照还在 → 凭空结算出枯竭（2026-11-30 作者报）。
    /// 所以自动打出必须显式跳过结算（`CardCmd.AutoPlay` 的 EnergySpent 恒为 0，根本不存在透支）。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card != this) return;

        int energyBefore = _energyBeforeSpend;
        int cost = _costAtPlay;
        _energyBeforeSpend = -1;
        _costAtPlay = -1;
        _spendSnapshotLocked = false;

        if (cardPlay.IsAutoPlay) return;
        if (!cardPlay.IsFirstInSeries) return;
        if (energyBefore < 0 || cost < 0 || !IsSpell) return;
        if (Owner is not { } owner) return;

        int deficit = Math.Max(0, cost - energyBefore);
        if (deficit <= 0) return;

        //诊断日志：出牌前能量 / 快照费用 / 结算时能量，排查"完整能量打出却涨枯竭"这类问题。
        MainFile.Logger.Info(
            $"[overdraft] {Id.Entry}: cost={cost} energyBefore={energyBefore} " +
            $"energyNow={owner.PlayerCombatState?.Energy} deficit={deficit}");

        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, deficit, owner.Creature, this);
    }

    // ───────────────────────── 守藏：被保留时触发 ─────────────────────────

    /// <summary>这张牌是否拥有可触发的守藏效果（本体关键词）。「保养藏书」用它筛手牌。</summary>
    public bool HasHoardEffect => IsHoard;

    /// <summary>
    /// 触发一次守藏效果（不做"是否被保留"的判定，由调用方决定时机）。
    /// 各牌走各自的 <see cref="OnHoardRetainedAsync"/>。
    /// </summary>
    internal Task TriggerHoardEffectAsync(PlayerChoiceContext choiceContext)
        => OnHoardRetainedAsync(choiceContext);

    /// <summary>
    /// 回合末弃牌前触发。**只有这张牌确实会被保留**时才算"被保留了一次"——守藏牌本身不一定带保留。
    /// 「会被保留」有两条来源（判据收在 <see cref="HoardEffects.WillBeRetainedThisFlush"/>）：
    ///   · 牌自己带保留 / 单回合保留（`ShouldRetainThisTurn`）；
    ///   · **整手不弃**——`Hook.ShouldFlush` 为 false（本体「稳定血清」/均衡的 RetainHandPower、
    ///     本模组的「酝酿」）。这类效果不给每张牌打单回合保留标记，只看 `ShouldRetainThisTurn`
    ///     会漏掉（2026-11-25 作者报「稳定血清的保留不触发守藏」）。
    /// 注意这个钩子对**所有**模型都会触发，必须先认牌、再认牌堆。
    /// </summary>
    public override async Task BeforeFlush(PlayerChoiceContext choiceContext, Player player)
    {
        if (!HasHoardEffect || Owner != player) return;
        if (Pile?.Type != PileType.Hand) return;
        // 只算"真的会被保留"的牌：守藏的口径是「被保留时」，不是「回合结束时还在手里」。
        // （带虚无的牌在这一步之前已经被消耗掉了，天然不在此列。）
        if (!HoardEffects.WillBeRetainedThisFlush(this, player)) return;

        // 触发提示：这张牌在手牌里就闪一下白光（2026-11-29 作者要求）。
        HoardVisuals.FlashWhite(this);

        // 「象牙梳」计数：这张牌被保留 → 一次守藏触发（带呵护的双效果牌在 CareHoardPower 侧跳过，不重复记）。
        await HoardEffects.NotifyHoardTriggered(choiceContext, player);

        await TriggerHoardEffectAsync(choiceContext);
    }

    /// <summary>守藏牌的"每次被保留"效果。默认什么都不做，由具体卡覆写。</summary>
    protected virtual Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
        => Task.CompletedTask;

    /// <summary>
    /// 以「这张牌」的名义获得格挡（守藏等**非出牌**时机专用）。
    ///
    /// ⚠️ `CreatureCmd.GainBlock(..., cardPlay: null)` 拿不到 `cardSource`，而本体
    /// `Hook.ModifyBlock` 只在 **cardSource != null** 时结算附魔的
    /// `EnchantBlockAdditive / EnchantBlockMultiplicative`——「轻捷」（Nimble）这类
    /// 加格挡的附魔会被整段跳过（2026-12-05 作者报「积累经验的守藏格挡不吃附魔」）。
    /// 这里按本体顺序（先加后乘）手动补上附魔修正，再交给 GainBlock 走敏捷/脆弱等其余修正。
    ///
    /// **敏捷不受影响**：`DexterityPower.ModifyBlockAdditive` 在 `cardSource == null` 时
    /// 按 `Owner == target` 判定，本来就吃得（只要 `ValueProp.Move` 且没带 `Unpowered`）。
    /// </summary>
    protected async Task GainBlockWithCardEnchantAsync(
        Creature creature, decimal amount, bool fast = false)
    {
        if (Enchantment is { } enchantment)
        {
            amount += enchantment.EnchantBlockAdditive(amount);
            amount *= enchantment.EnchantBlockMultiplicative(amount);
        }

        await CreatureCmd.GainBlock(creature, amount, ValueProp.Move, cardPlay: null, fast);
    }

    // ───────────────────────── 攻击起手式 ─────────────────────────

    /// <summary>
    /// "从这张牌打出的攻击"的统一起手式。
    ///
    /// 存在的唯一理由：**0.111 的 <c>FromCard</c> 多了一个 <c>CardPlay</c> 参数**
    /// （0.107 是单参）。全模组的攻击都走这里，参数差异就只在这一个地方处理。
    ///
    /// 用法：<c>await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(t).Execute(ctx);</c>
    /// </summary>
    protected AttackCommand Attack(decimal damagePerHit, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damagePerHit);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    /// <summary>同上，但打的是随战斗状态动态计算的伤害（<see cref="CalculatedDamageVar"/>）。</summary>
    protected AttackCommand Attack(CalculatedDamageVar damage, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damage);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    // ───────────────────────── 施法动画 ─────────────────────────

    /// <summary>
    /// **技能牌 / 能力牌统一播施法动画**（作者 2026-11-24 要求）。
    ///
    /// 引擎**不会**自动给技能/能力播施法——本体每张牌是在自己的 `OnPlay` 里手动
    /// `CreatureCmd.TriggerAnim(owner.Creature, "Cast"/"PowerUp", character.CastAnimDelay)`。
    /// 学者卡有 60+ 张，逐卡写太散，所以收在基类的 `BeforeCardPlayed`（引擎在 `OnPlay`
    /// 之前、每段播放都会调一次），按 `CardType` 统一分派：
    ///   · Skill → `"Cast"`（施法动画 + 施法音效）；
    ///   · Power → `"PowerUp"`（能力牌用本体的 PowerUp 通道，同样映射到 cast 帧）；
    ///   · Attack → 不处理，攻击帧由攻击命令自己的 attacker anim 触发。
    /// 传的是角色自己的 `CastAnimDelay`/`PowerUpAnimDelay`（学者目前沿用占位角色的 0.25s），
    /// 只影响"等多久再继续结算"，不影响序列帧本身的 24fps 播放时长。
    /// </summary>
    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Card != this) return;
        if (Owner is not { } owner) return;

        switch (Type)
        {
            case CardType.Skill:
                await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);
                break;
            case CardType.Power:
                await CreatureCmd.TriggerAnim(owner.Creature, "PowerUp", owner.Character.PowerUpAnimDelay);
                break;
        }
    }
}
