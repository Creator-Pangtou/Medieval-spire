using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 强化术（Enhancement）——2 费罕见技能，法术，**多人模式专属**。
/// **随机 1（+智慧）名玩家获得 1（2）+智慧 点力量与敏捷。**
///
/// 设计稿的 `*1*` / `*1（2）*` 都带星号 = 受智慧影响（蓝字）：
///   · 随机玩家数 = 1 + 智慧；
///   · 力量/敏捷   = 1（升级 2）+ 智慧；
/// 与魔弹术/点金术同一套 `WisdomScaledVar` 写法，卡面 `{CalculatedPlayers:diff()}` /
/// `{CalculatedStat:diff()}` 与实际结算读同一个 `Calculate(null)`。
///
/// 随机选人走 `RunState.Rng.CombatTargets`（多人同一条流，逐个 NextItem 不放回）；
/// 可包括自己（牌面写的是「玩家」）。
/// </summary>
public sealed class Enhancement : ScholarCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint
        => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationExtraVar(1m),
        new DynamicVar("PlayersBase", 1m),
        new DynamicVar("StatBase", 1m),
        new WisdomScaledVar("CalculatedPlayers", "PlayersBase").WithMultiplier(WisdomMultiplier),
        new WisdomScaledVar("CalculatedStat", "StatBase").WithMultiplier(WisdomMultiplier)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromPower<StrengthPower>(),
            HoverTipFactory.FromPower<DexterityPower>()
        ]);

    public Enhancement()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        int count = (int)((CalculatedVar)DynamicVars["CalculatedPlayers"]).Calculate(null);
        decimal stat = ((CalculatedVar)DynamicVars["CalculatedStat"]).Calculate(null);
        if (count <= 0 || stat <= 0m) return;

        List<Creature> pool = state.Players
            .Where(p => p.Creature is { IsAlive: true })
            .Select(p => p.Creature)
            .ToList();

        var rng = owner.RunState.Rng.CombatTargets;
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            Creature? pick = rng.NextItem(pool);
            if (pick is null) break;
            pool.Remove(pick);

            await PowerCmd.Apply<StrengthPower>(choiceContext, pick, stat, owner.Creature, this);
            await PowerCmd.Apply<DexterityPower>(choiceContext, pick, stat, owner.Creature, this);
        }
    }

    /// <summary>升级：力量/敏捷 1 → 2（智慧加成不变）。</summary>
    protected override void OnUpgrade()
        => DynamicVars["StatBase"].UpgradeValueBy(1m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
