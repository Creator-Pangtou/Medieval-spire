using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Random;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 起舞（Dancing）—— 1 费罕见技能，**多人模式专属**。消耗。
/// **所有玩家**各获得 2（升级 3）点能量；然后**变化所有玩家手牌中所有牌的耗能**（随机 0~3）。
///
/// ## 两半各有现成模板
///  · 能量：照本体「能量涌动」（EnergySurge，多人专属，同样是"所有玩家获得能量"）——
///    遍历 <c>CombatState.Players</c> 逐个 `PlayerCmd.GainEnergy`（**不是** `PlayerCombatState.GainEnergy`，
///    前者才走 `ModifyEnergyGain` 钩子链）。
///  · 改费：机制逐字照本模组「随想」（<see cref="Capriccio"/>）——
///    `card.EnergyCost.SetThisCombat(rng.NextInt(4))`，跳过 X 费 / 负费 / 有固定费用的吟游牌，
///    并给在桌上的卡面放一个 `PlayRandomizeCostAnim()`。
///
/// ⓘ 随机走 `RunState.Rng.CombatEnergyCosts`（本体"费用随机化"那一条流）——
///   遍历顺序固定为"玩家顺序 × 手牌顺序"，两端一致，多人下不会分叉。
///   `NCard.FindOnTable` 对**别人的手牌**多半返回 null（那不在这台机器的桌面上），
///   所以动画是"能放就放"（`?.` 兜住），不影响结算。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/dancing.png` + `big/`。
/// </summary>
public sealed class Dancing : BardCard
{
    private const string _energyKey = "Energy";

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        EnergyHoverTip
    ];

    public Dancing()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //① 所有玩家各得 N 点能量（照本体「能量涌动」）。
        foreach (Player player in combatState.Players)
        {
            await PlayerCmd.GainEnergy(DynamicVars[_energyKey].IntValue, player);
        }

        //② 变化所有玩家手牌的耗能（机制照「随想」）。
        Rng rng = owner.RunState.Rng.CombatEnergyCosts;

        foreach (Player player in combatState.Players)
        {
            //先快照再遍历 —— 改费会让卡面刷新，别抱着实时视图。
            foreach (CardModel card in PileType.Hand.GetPile(player).Cards.ToList())
            {
                if (card.EnergyCost.CostsX) continue;
                if (card.EnergyCost.Canonical < 0) continue;
                if (card is BardCard bard && bard.HasFixedCost) continue;

                card.EnergyCost.SetThisCombat(rng.NextInt(4));
                NCard.FindOnTable(card)?.PlayRandomizeCostAnim();
            }
        }
    }

    protected override void OnUpgrade()
    {
        //升级：能量 2 → 3（设计稿的 `ee（eee）`）。
        DynamicVars[_energyKey].UpgradeValueBy(1m);
    }
}
