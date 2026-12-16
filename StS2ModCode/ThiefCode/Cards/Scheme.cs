using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 谋划（Scheme）——盗贼的**初始预谋来源**：1 费技能，获得 1（2）点预谋，
/// 并给目标 **1 层虚弱和 1 层弱点**（2026-10-06 用户给这条加了"虚弱"）。
///
/// 设计稿是「1费技能：预谋2（3）。给予1层虚弱和弱点。」（2026-10-12 作者把预谋从 `1（2）` 改成 `2（3）`）
/// ——注意卡面那个「预谋2（3）」是**获得 2（3）点预谋当前值**（不是上限），升级只抬这个数；
/// 两种减益固定 1 层、不随升级变化。
///
/// **两种减益共用一个数值**（与「扬沙」同一写法）：一个 `DynamicVar` 喂两处 `PowerCmd.Apply`，
/// 升级时永远同步，不会"改了虚弱忘了弱点"。
///
/// 为什么这张卡必须存在：预谋的规则是"攒 → 一发 → 清空"，没有产预谋的牌整套机制跑不起来，
/// 也就无法在游戏里验证。
///
/// 卡面文案里「预谋」是**自定义关键词**（<see cref="ThiefKeywords.Premeditation"/>，
/// 挂在 `CanonicalKeywords` 上，hover 自动）——玩家 hover 那个词就能读到完整规则；
/// 这一点对预谋尤其重要：它的 power 是隐藏的（`IsVisibleInternal =&gt; false`），
/// 卡面 hover 是玩家唯一能读到规则的地方。
/// 两种减益都是 power 不是关键词，hover 走下面的 `ExtraHoverTips`。
/// </summary>
public sealed class Scheme : ThiefCard
{
    /// <summary>获得的预谋当前值（基础 2，升级 3）——设计稿里的 `预谋2（3）`。</summary>
    private const string PremeditationKey = "Premeditation";

    /// <summary>给目标的两种减益**共享**的层数（固定 1，不随升级变化）。</summary>
    private const string DebuffKey = "Weakness";

    private const decimal PremeditationGain = 2m;
    private const decimal DebuffStacks = 1m;

    /// <summary>只挂「预谋」。两种减益都不做成关键词（本体易伤/虚弱/污染也都是 power 不是 keyword），
    /// 它们的 hover 由下面的 ExtraHoverTips 提供。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ThiefKeywords.Premeditation];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PremeditationKey, PremeditationGain),
        new DynamicVar(DebuffKey, DebuffStacks)
    ];

    /// <summary>
    /// 两种减益的悬浮说明：虚弱（本体 <see cref="WeakPower"/>）与弱点（自家的 <see cref="WeakpointPower"/>）。
    /// 预谋**不**在这里加 —— 它的 power 没有图标也没有词条，说明走卡面上那个关键词 tag（见类注释）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    public Scheme()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //加预谋作用于**自己**（用 Owner，不是 cardPlay.Target）——
        //而且必须走 Premeditation.GainAsync：它负责钳上限与挂"已揭示"标记。
        await Premeditation.GainAsync(
            choiceContext, Owner, (int)DynamicVars[PremeditationKey].BaseValue);

        //两种减益共用一个数值（2026-10-06 用户给谋划加了"虚弱"）——
        //与「扬沙」同一写法：一个 DynamicVar 喂两处 Apply，升级时永远同步。
        decimal stacks = DynamicVars[DebuffKey].BaseValue;
        await PowerCmd.Apply<WeakPower>(choiceContext, target, stacks, Owner.Creature, this);
        await PowerCmd.Apply<WeakpointPower>(choiceContext, target, stacks, Owner.Creature, this);
    }

    /// <summary>升级：预谋从 1 提到 2（弱点层数不变）——设计稿里的 `（2）`。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[PremeditationKey].UpgradeValueBy(1m);
    }
}
