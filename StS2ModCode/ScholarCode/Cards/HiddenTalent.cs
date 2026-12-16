using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 韬光养晦（Hidden Talent）——1 费罕见技能，**多人模式专属**。
/// 获得 5（8）点格挡；**所有玩家在本回合保留手牌**。
///
/// · 格挡是这张牌自己获得的 → 用 `BlockVar(Move)`，`GainsBlock` 自动为真、吃敏捷/脆弱；
/// · 「本回合保留手牌」复用本体 <see cref="RetainHandPower"/>（均衡 / 稳定血清同款）：
///   给**每名玩家**各挂 1 层，`ShouldFlush` 会对每个主人各生效一次，
///   `AfterSideTurnEnd` 自动扣到 0 —— 不需要自己写回合清理。
/// </summary>
public sealed class HiddenTalent : ScholarCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint
        => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    /// <summary>描述里提到「保留」→ 挂关键词 hover（自定义卡不会自动挂原版关键词说明）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(CardKeyword.Retain)]);

    public HiddenTalent()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        //所有玩家（每个玩家各挂一份 RetainHandPower；死人不挂）。
        foreach (Player player in state.Players)
        {
            if (player.Creature.IsDead) continue;

            await PowerCmd.Apply<RetainHandPower>(
                choiceContext, player.Creature, 1m, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(3m);
}
