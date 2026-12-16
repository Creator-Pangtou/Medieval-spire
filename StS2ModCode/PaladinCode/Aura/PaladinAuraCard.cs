using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Cards;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Aura;

/// <summary>
/// 圣骑士光环牌的共同基类。
///
/// ## 生命周期
///   · 打出时：`OnPlay` → 确保 <see cref="AuraManagerPower"/> 在场 →
///     移除同名牌的旧光环（替换本身不再附带额外结算）→ 剩余回合 = 2 →
///     **立刻结算一次卡牌本身的效果**（这次结算**不算光环触发**，见
///     <see cref="TriggerAuraAndNotify"/>；与「冲击」的额外次数是叠加关系）→
///     再按「冲击」层数追加触发；
///   · 最后调用 `CardPileCmd.Add(this, AuraPile.Aura, ...)` 把牌搬进光环堆。
///     本体 `CardModel.OnPlayWrapper` 收尾时看到当前牌堆已经不是 `Play`，就不会再把它
///     塞进弃牌堆/消耗堆（TrainerMod 的 CommandPile 同款做法）。
///   · 之后由 <see cref="AuraManagerPower"/> 在接下来 2 个回合开始时触发 <see cref="TriggerAura"/>；
///     剩余回合归零或同名牌重打时，<see cref="MoveOutOfPile"/> 把牌搬去弃牌堆/消耗堆。
///
/// ## 为什么是「打出结算 1 次 + 2 个回合开始」
/// 原先只有"替换旧光环"才立刻结算，收益全部压在回合开始。改成打出即结算后，
/// 总次数仍是 3 次（1 次打出结算 + 2 次回合开始），但收益提前一个回合到手；
/// 「光环增幅」加的仍然是**回合开始**的持续回合数。
///
/// ## 所有效果实时结算（无快照）
/// 伤害/格挡都在结算时用 `ValueProp.Move` + dealer/cardSource=这张光环正常走管线，
/// 会吃当前的力量、易伤、威严、虚弱、敏捷和荣耀。
///
/// **打出那一次走正常出牌管线**（2026-11-12 作者口径）：用 `AttackCommand` /
/// 带 CardPlay 的 `GainBlock` 结算，所以会正常吃到活力、「重放」附魔、荆棘反伤等
/// "出牌才有"的效果；**光环堆里的触发**（回合开始 / 冲击 / 审判光环）不是出牌，
/// 仍用 `CreatureCmd.Damage` 并照文档屏蔽荆棘（<see cref="AuraThornsSuppressionPatch"/>）。
/// </summary>
public abstract class PaladinAuraCard : PaladinCard
{
    /// <summary>在光环堆里还剩几个回合开始触发（战斗克隆上的普通字段，不写存档）。</summary>
    public int RemainingTurns { get; internal set; }

    /// <summary>
    /// 每个回合开始触发几次。**现在是固定 1 次**：光环改成"打出即触发"之后，
    /// 重放（Replay / 华彩）只在**打出时**各结算一次，光环堆里的回合开始不再因重放多触发。
    /// 字段保留，供以后需要"每回合多段触发"的牌使用。
    /// </summary>
    public int TriggersPerTurnStart { get; internal set; } = 1;

    /// <summary>
    /// **打出那一次触发**的目标（玩家按正常出牌选的那个敌人）。
    /// 回合开始 / 「冲击」的后续触发为 null，单目标光环会退回随机选敌。
    /// 只在 <see cref="OnPlay"/> 里短暂赋值，触发完立刻清空。
    /// </summary>
    protected Creature? PlayTriggerTarget { get; private set; }

    /// <summary>
    /// 这张牌**正在被打出**时的 CardPlay；只在 OnPlay 调用
    /// <see cref="TriggerAuraAndNotify"/> 的期间非空。
    /// 非空 → 伤害/格挡走正常出牌管线（吃活力、附魔、荆棘反伤）；
    /// 空（回合开始 / 冲击 / 审判光环的嵌套触发）→ 走光环触发管线。
    /// </summary>
    protected CardPlay? PlayContext { get; private set; }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [PaladinKeywords.Aura];

    protected PaladinAuraCard(int cost, CardType type, CardRarity rarity, TargetType target)
        : base(cost, type, rarity, target)
    {
    }

    protected sealed override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 第一次打出：登记光环。
        // Replay 的后续打出（IsFirstInSeries == false）时，这张牌已经在光环堆里，
        // 不能再走登记流程；重放的额外次数只在**打出时**各结算一次卡牌效果，
        // 光环堆里的回合开始触发永远只有 1 次（打出不算触发，见 TriggerAuraAndNotify 注释）。
        if (cardPlay.IsFirstInSeries)
        {
            if (Pile?.Type != PileType.Play) return;

            await EnsureManager(choiceContext);

            // 同名牌的旧光环先按消耗/弃牌规则搬出。替换本身不再附带额外结算——
            // 那次结算就是下面"打出时结算一次卡牌效果"，否则总次数会变成 4 次。
            await RemoveSameAura(choiceContext);

            // 持续 2 回合：接下来两个回合开始各触发一次（「光环增幅」加的是这里）。
            RemainingTurns = 2 + AuraAmplificationPower.BonusTurns(Owner.Creature);
            TriggersPerTurnStart = 1;

            // **打出时结算一次「卡牌本身的效果」**：收益提前一回合到手。
            // 注意：这一次**不算光环触发**（2026-11-11 作者口径）——不响光环圆环、
            // 不结算「光环余波」这类"每当你触发光环时"的监听；触发只算回合开始与
            // 卡牌主动触发（冲击的额外次数走 TriggerImpact，是另一条路径）。
            // 这一次**沿用玩家出牌时选的目标**（单目标光环已改成 AnyEnemy），
            // 之后的回合开始触发仍然随机选敌。
            PlayTriggerTarget = cardPlay.Target;
            try
            {
                await TriggerAuraAndNotify(
                    choiceContext, notifyAsTrigger: false, playContext: cardPlay);
            }
            finally
            {
                PlayTriggerTarget = null;
            }

            await TriggerImpact(choiceContext);

            // Bottom = 追加到队尾：光环堆是**队列**，先进入的在左侧，触发也从左到右。
            await CardPileCmd.Add(this, AuraPile.Aura, CardPilePosition.Bottom, null);
            return;
        }

        // 重放：每一次额外打出都结算一次「卡牌本身的效果」——重放同样属于**打出**，
        // 不算光环触发（不响圆环、不结算光环余波）。
        // 不再增加光环堆里"每回合开始触发几次"——那里永远是 1 次。
        // 目标沿用这次重放携带的目标（没有就由 PickSingleTarget 随机）。
        if (Pile?.Type != AuraPile.Aura) return;
        if (CombatManager.Instance.IsOverOrEnding) return;

        PlayTriggerTarget = cardPlay.Target;
        try
        {
            await TriggerAuraAndNotify(
                choiceContext, notifyAsTrigger: false, playContext: cardPlay);
        }
        finally
        {
            PlayTriggerTarget = null;
        }

        await TriggerImpact(choiceContext);
    }

    /// <summary>回合开始 / 冲击额外触发时执行的光环效果。</summary>
    public abstract Task TriggerAura(PlayerChoiceContext choiceContext);

    /// <summary>
    /// 「光环普照」在场时，把这次触发**同样的增益**镜像给其他玩家。
    /// 默认空实现；只有增益型光环（振奋 / 巨力 / 神圣 / 圣愈）覆写。
    /// **只会在真实触发时被调用**（`TriggerAuraAndNotify` 的 notifyAsTrigger 分支）——
    /// "打出光环牌结算一次"不镜像（2026-11-11 口径）。
    /// </summary>
    public virtual Task TriggerAuraOnAllies(PlayerChoiceContext choiceContext)
        => Task.CompletedTask;

    /// <summary>其他玩家（不含自己）的存活角色；没有队友时返回空表。</summary>
    protected IReadOnlyList<Creature> AlliedPlayers =>
        Owner.Creature.CombatState?.PlayerCreatures
            .Where(c => c.IsAlive && c.IsPlayer && c != Owner.Creature)
            .ToList() ?? [];

    /// <summary>
    /// 执行一次光环效果。
    ///
    /// **「触发」的判定口径（作者 2026-11-11 明确）**：
    ///   · 打出光环 = 正常打出这张牌，结算的是**卡牌本身的效果**，**不算触发**
    ///     （不响金色光环圆环、不结算「光环余波」这类"每当你触发光环时"的监听）；
    ///   · 触发 = 回合开始时光环堆里光环的触发，或卡牌主动触发光环堆中的光环
    ///     （冲击的额外次数、神圣新星 / 审判光环 / 通用光环）。
    /// 因此调用方用 <paramref name="notifyAsTrigger"/> 区分：打出路径传 false。
    /// </summary>
    public async Task TriggerAuraAndNotify(
        PlayerChoiceContext choiceContext, bool notifyAsTrigger = true,
        CardPlay? playContext = null)
    {
        // 重入保护：同一张牌在一次触发链里只触发一次。神圣新星 / 审判光环这类
        // "再触发一个光环"的效果被「神授之术」光环化后可能成环（异步递归永远不返回 → 战斗卡死）。
        if (!AuraTriggerGuard.TryEnter(this)) return;
        // 打出的那一次由调用方传 playContext；嵌套触发/回合开始都是 null（不继承）。
        CardPlay? previousPlay = PlayContext;
        PlayContext = playContext;
        try
        {
            // 金色扩散圆环：只有"真触发"才响（打出不算触发，被重入保护跳过的不响）。
            if (notifyAsTrigger)
            {
                AuraRingVfx.Show(Owner);
            }

            await TriggerAura(choiceContext);

            // 「光环普照」：真实触发时把同样的增益镜像给队友（打出结算那次不镜像）。
            if (notifyAsTrigger && Owner.Creature.GetPower<AuraRadiancePower>() != null)
            {
                await TriggerAuraOnAllies(choiceContext);
            }

            if (notifyAsTrigger)
            {
                await AuraAftermathPower.NotifyAsync(choiceContext, Owner);
                // 「圣钉」一类"每触发 N 次光环"的监听：与光环余波同一口径。
                await AuraTriggerSignal.RaiseAsync(choiceContext, Owner);
            }
        }
        finally
        {
            PlayContext = previousPlay;
            AuraTriggerGuard.Exit(this);
        }
    }

    private async Task EnsureManager(PlayerChoiceContext choiceContext)
    {
        if (Owner.Creature.GetPower<AuraManagerPower>() != null) return;

        await PowerCmd.Apply<AuraManagerPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, null, silent: true);
    }

    private async Task<bool> RemoveSameAura(PlayerChoiceContext choiceContext)
    {
        var pile = AuraPile.Aura.GetPile(Owner);
        List<PaladinAuraCard> oldAuras = pile.Cards
            .OfType<PaladinAuraCard>()
            .Where(c => c != this && c.Id.Equals(Id))
            .ToList();

        foreach (PaladinAuraCard old in oldAuras)
        {
            await MoveOutOfPile(choiceContext, old);
        }

        return oldAuras.Count > 0;
    }

    private async Task TriggerImpact(PlayerChoiceContext choiceContext)
    {
        ImpactPower? impact = Owner.Creature.GetPower<ImpactPower>();
        if (impact == null) return;

        for (int i = 0; i < impact.Amount; i++)
        {
            if (CombatManager.Instance.IsOverOrEnding) break;
            await TriggerAuraAndNotify(choiceContext);
        }
    }

    /// <summary>
    /// 把一张光环从光环堆搬去弃牌堆/消耗堆。
    /// 本体 `CardPileCmd.Add` 看到旧堆是自定义堆、卡面不可见时，会在旧堆的
    /// `GetTargetPosition`（光环球）创建卡面并飞向目标堆/消耗特效，所以这里
    /// 不需要手工造 NCard。
    /// </summary>
    public static async Task MoveOutOfPile(PlayerChoiceContext choiceContext, PaladinAuraCard card)
    {
        await MoveOutOfPile(choiceContext, (CardModel)card);
    }

    /// <summary>通用版：原生光环与「神授之术」赋予的光环都能按消耗/弃牌规则搬出。</summary>
    public static async Task MoveOutOfPile(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card.Pile?.Type != AuraPile.Aura) return;

        if (card.Keywords.Contains(CardKeyword.Exhaust))
        {
            await CardCmd.Exhaust(choiceContext, card);
        }
        else
        {
            await CardPileCmd.Add(card, PileType.Discard, CardPilePosition.Bottom, null);
        }
    }

    /// <summary>
    /// 当前正在结算的**光环触发**伤害层数（打出那一次不计入）。荆棘补丁据此跳过
    /// 光环触发伤害的荆棘反伤，不影响同一段流程里其他来源的伤害。
    /// </summary>
    internal static int AuraDamageDepth;

    /// <summary>
    /// 按**结算时**的战斗状态正常结算光环伤害：`ValueProp.Move` + dealer/cardSource=这张光环，
    /// 会让力量、易伤、威严、虚弱等正常参与伤害修正。
    ///   · <see cref="PlayContext"/> 非空（打出那一次）→ 正常攻击管线，吃活力/附魔/荆棘反伤；
    ///   · 空（光环堆触发）→ `CreatureCmd.Damage`，荆棘由 <see cref="AuraThornsSuppressionPatch"/> 跳过。
    /// 0.111 的 `CreatureCmd.Damage` 多一个 `CardPlay?` 参数，用 `#if BETA` 分叉。
    /// </summary>
    protected async Task DealAuraDamage(
        PlayerChoiceContext choiceContext, IReadOnlyList<Creature> targets, decimal amount)
    {
        if (targets.Count == 0) return;

        // 打出那一次：正常攻击管线（会吃活力、附魔、荆棘反伤）。
        // 多目标光环（进攻光环 / 高阶光环）的 targets 恒等于"所有可命中敌人"，
        // 所以多目标直接用 TargetingAllOpponents；单目标沿用玩家选的那个敌人。
        if (PlayContext is { } play)
        {
            AttackCommand command = Attack(amount, play);
            command = targets.Count == 1
                ? command.Targeting(targets[0])
                : command.TargetingAllOpponents(Owner.Creature.CombatState!);
            await command.WithHitFx("vfx/vfx_attack_slash").Execute(choiceContext);
            return;
        }

        // 光环堆触发：不是出牌，照文档屏蔽荆棘。
        AuraDamageDepth++;
        try
        {
            await EngineCompat.DamageAsync(choiceContext, targets, amount, ValueProp.Move, Owner.Creature, this, null);
        }
        finally
        {
            AuraDamageDepth--;
        }
    }

    /// <summary>
    /// 当前是否正在结算光环格挡。光环触发不是出牌，所以格挡管线**不传 CardPlay**；
    /// 靠这个标记让 <see cref="Powers.GloryPower"/> 仍把光环格挡视为"自己卡牌给的格挡"。
    /// </summary>
    internal static int AuraBlockDepth;

    /// <summary>
    /// 按结算时的敏捷/荣耀正常获得光环格挡。
    ///   · <see cref="PlayContext"/> 非空（打出那一次）→ 带真实 CardPlay 走正常格挡管线；
    ///   · 空（光环堆触发）→ 不算出牌，不传 CardPlay，也避免按 CardPlay 记账的遗物误判。
    ///
    /// ⚠️ **触发路径的格挡类附魔必须手动补**：本体 `Hook.ModifyBlock` 是从 `cardPlay?.Card`
    /// 取附魔的，我们传 null 就永远取不到（灵巧 Nimble / 粘稠 Goopy 这类"加格挡数值"的附魔
    /// 会静默失效）。这里按 Hook 里的同一顺序补：先附加、再乘倍率。伤害那条不用补——
    /// `Hook.ModifyDamage` 走的是 `cardSource`，`DealAuraDamage` 已经传了这张牌。
    /// </summary>
    protected async Task GainAuraBlock(decimal amount)
    {
        // 打出那一次：带上真实 CardPlay 走正常格挡管线（附魔、按卡牌记账的遗物都自动生效）。
        if (PlayContext is { } play)
        {
            await CreatureCmd.GainBlock(
                Owner.Creature, amount, ValueProp.Move, play);
            return;
        }

        // ⚠️ 光环堆触发不是出牌：本体 `Hook.ModifyBlock` 从 cardPlay?.Card 取附魔，
        // 这里传 null 就永远取不到（灵巧 Nimble / 粘稠 Goopy 这类"加格挡数值"的附魔），
        // 所以手动补：先附加、再乘倍率，与 Hook 里的顺序一致。
        if (Enchantment is { } enchantment)
        {
            amount += enchantment.EnchantBlockAdditive(amount);
            amount *= enchantment.EnchantBlockMultiplicative(amount);
        }

        AuraBlockDepth++;
        try
        {
            await CreatureCmd.GainBlock(
                Owner.Creature, amount, ValueProp.Move, null);
        }
        finally
        {
            AuraBlockDepth--;
        }
    }

    /// <summary>当前所有可命中的活敌。</summary>
    protected IReadOnlyList<Creature> HittableEnemies
        => Owner.Creature.CombatState?.HittableEnemies ?? [];

    /// <summary>
    /// 单目标光环选目标：
    ///   · 打出那一次 → 用玩家出牌时选的敌人（<see cref="PlayTriggerTarget"/>）；
    ///   · 回合开始 / 冲击 → 退回 <c>Rng.CombatTargets</c> 随机，多人两端一致。
    /// 没有可命中敌人时返回 null，调用方直接跳过。
    /// </summary>
    protected Creature? PickSingleTarget()
    {
        IReadOnlyList<Creature> enemies = HittableEnemies;
        if (PlayTriggerTarget is { IsAlive: true } chosen && enemies.Contains(chosen))
        {
            return chosen;
        }

        return enemies.Count == 0 ? null : Owner.RunState.Rng.CombatTargets.NextItem(enemies);
    }

    /// <summary>
    /// 战斗内「随机生成一张光环牌」的候选池（援军 / 增援光环共用）。
    ///
    /// 稀有度口径照本体的 <c>CardFactory.FilterForCombat</c>：**Ancient / Event / Token
    /// 不进随机池**——「高阶光环」是古老牙齿（Archaic Tooth）专属的 Ancient，只能作为
    /// 「初阶光环」的跨模升级产物存在，不能被随机生成。
    /// <paramref name="excludeBasic"/> 供「援军」额外排除初始牌品质「初阶光环」（设计稿口径：
    /// 援军不包含初阶光环）；<paramref name="exclude"/> 用来排除生成源自己
    /// （「增援光环」防止回合开始递归生成自己）。
    /// </summary>
    public static List<CardModel> RandomGenerationCandidates(
        Player owner, bool excludeBasic, CardModel? exclude = null)
    {
        IEnumerable<PaladinAuraCard> auras = ModelDb.CardPool<PaladinCardPool>()
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .OfType<PaladinAuraCard>()
            .Where(aura => aura.CanBeGeneratedInCombat)
            .Where(aura => aura.Rarity is not (CardRarity.Ancient or CardRarity.Event or CardRarity.Token));

        if (excludeBasic)
        {
            auras = auras.Where(aura => aura.Rarity != CardRarity.Basic);
        }

        if (exclude != null)
        {
            ModelId excludeId = exclude.Id;
            auras = auras.Where(aura => aura.Id != excludeId);
        }

        return auras.Cast<CardModel>().ToList();
    }
}
