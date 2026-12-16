using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔法匕首（Magic Dagger）——罕见攻击：1 费，**保留 + 消耗**，造成 7 点伤害。
/// **可以被升级任意次。守藏：在本场战斗中升级这张牌。**
///
/// 升级增量取「+3、+4、+5…」：`UpgradeInternal` 会先 `CurrentUpgradeLevel++` 再调
/// <see cref="OnUpgrade"/>，所以增量 = 2 + CurrentUpgradeLevel → 7 → 10 → 14 → 19 …
/// <see cref="MaxUpgradeLevel"/> 放到 999 表示"任意次"（标题会自动显示 +N）。
/// 守藏每回合被保留都会升级一次，是主要的成长来源。
/// </summary>
public sealed class MagicDagger : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust, ScholarKeywords.Hoard];

    public override int MaxUpgradeLevel => 999;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public MagicDagger()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>第 N 次升级 +（2 + N）：+3、+4、+5……</summary>
    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m + CurrentUpgradeLevel);

    /// <summary>守藏：本场战斗中升级这张牌（可无限次）。</summary>
    protected override Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        CardCmd.Upgrade(this);
        return Task.CompletedTask;
    }
}
