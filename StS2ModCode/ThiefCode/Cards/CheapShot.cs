using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗箭（Cheap Shot）——普通攻击：造成 9（11）点伤害。**这张牌不会清空预谋值**。
///
/// 机制上是"攻击牌里唯一不消耗预谋的那张"：它照样吃预谋的伤害倍率（倍率在
/// <c>PremeditationPower.ModifyDamageMultiplicative</c> 里按"是不是攻击牌"给），
/// 但打出后那一整叠预谋**保留**下来，可以接着攒或接着打。
///
/// 实现靠 <see cref="ThiefCard.ClearsPremeditation"/> 覆写成 false：
/// 清空动作在 `PremeditationPower.AfterCardPlayed` 里，由**那边**来问牌要不要清
/// （本体惯用法：规则持有方去问牌，对照 `ConquerorPower`/`HangPower`）。
/// 卡自己无法"取消"别人已经排进队列的调用，所以只能这样写。
/// </summary>
public sealed class CheapShot : ThiefCard
{
    /// <summary>打出后不清空预谋值（本模组目前唯一的例外）。</summary>
    public override bool ClearsPremeditation => false;

    public CheapShot()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);
    }

    /// <summary>升级：9 → 11（设计稿的 `9（11）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
