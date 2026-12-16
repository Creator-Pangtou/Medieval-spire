using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗算（Ambush）——罕见攻击：0 费，**固有**、**消耗**。
/// **先给予 2（3）层弱点，再造成 6 点伤害** —— 顺序是刻意的（设计稿专门注明）。
///
/// ## 为什么顺序不能反
/// 弱点是 <see cref="WeakpointPower"/> 上的 `ModifyDamageAdditive`（"受到的攻击伤害 +层数"）。
/// 加成是在 `CreatureCmd.Damage` **结算那一刻**去问那个 power 的，所以：
///  · 先上弱点 → 这一击的 6 点变成 6+2（8）/ 6+3（9）；
///  · 反过来的话，这一击打完了弱点才挂上，只能让**下一张**牌吃到。
/// 实现上就是 `await` 的顺序：`PowerCmd.Apply<WeakpointPower>` 先落定，再走攻击命令。
///
/// ## 它和预谋的关系（没写进卡面，但玩家会感受到）
/// 暗算是**攻击牌**，所以照常吃预谋的伤害倍率、也照常在打出后**清空**预谋
/// （没覆写 `ClearsPremeditation`）。它是 0 费固有牌 —— 开局第一张打出去、把攒的预谋一次花掉，
/// 正是它的用法。
///
/// "固有"和"消耗"都是内置关键词：引擎自己处理"开局上手"与"打完去消耗堆"，
/// 卡面文案里**不用手写**（引擎会自动排在描述下方）。
/// </summary>
public sealed class Ambush : ThiefCard
{
    /// <summary>描述里 <c>{Weakness}</c> 占位符的名字（与「谋划」同键名）。</summary>
    private const string WeaknessKey = "Weakness";

    /// <summary>固有 + 消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Innate, CardKeyword.Exhaust];

    public Ambush()
        : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        //弱点层数：基础 2，升级 3（设计稿 2026-10-11 的 `2（3）`，此前是 `1（2）`）。伤害固定 6 不随升级变化。
        new DynamicVar(WeaknessKey, 2m)
    ];

    /// <summary>弱点是 power 不是关键词，卡面 hover 得自己挂（与「谋划」同款）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //⚠️ 先弱点、后伤害 —— 反了的话这一击吃不到加成，见类注释。
        await PowerCmd.Apply<WeakpointPower>(
            choiceContext, target, DynamicVars[WeaknessKey].BaseValue, Owner.Creature, this);

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);
    }

    /// <summary>升级：弱点 2 → 3（伤害不变，设计稿的 `6` 没有括号）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[WeaknessKey].UpgradeValueBy(1m);
    }
}
