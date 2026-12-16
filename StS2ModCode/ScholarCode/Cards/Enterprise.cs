using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 进取（Enterprise）——1 费稀有能力，**多人模式专属**。升级后获得固有。
/// **本场战斗中，其他玩家生成的卡牌会被升级。**
///
/// 逻辑在 <see cref="EnterprisePower"/>：挂在打出者身上，
/// `AfterCardGeneratedForCombat` 里按 `creator != 自己` 判定「其他玩家生成」。
/// 不叠加（重复打出只会刷新同一份 power）；多个玩家各打一张互不冲突。
/// </summary>
public sealed class Enterprise : ScholarCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint
        => CardMultiplayerConstraint.MultiplayerOnly;

    public Enterprise()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<EnterprisePower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿的「（固有）」）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
