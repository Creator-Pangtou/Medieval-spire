using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 恩典（Grace）——多人专属稀有技能：1（0）费，消耗。
/// 选择一个效果：所有玩家获得 3 层荣耀 / 所有玩家失去 3 层荣耀。
///
/// 选项界面照「初阶光环」的做法，用展示载体卡片（**先用「神圣之躯」「堕落之魂」**，
/// 作者指定；它们不会被真的打出）；选中后对**所有存活玩家**统一走
/// <see cref="GloryHelper.AddAsync"/>（受各自上下限约束）。
/// </summary>
public sealed class Grace : PaladinCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint =>
        CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Glory)
    ];

    public Grace()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        // 展示载体：先用「神圣之躯」（获得荣耀）与「堕落之魂」（失去荣耀）。
        CardModel gainOption = combatState.CreateCard<DivineBody>(Owner);
        CardModel loseOption = combatState.CreateCard<FallenSoul>(Owner);

        List<CardModel> options = [gainOption, loseOption];
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(
            choiceContext, options, Owner);
        if (chosen is null) return;

        int delta = chosen is DivineBody ? 3 : -3;

        foreach (Creature player in combatState.PlayerCreatures
                     .Where(c => c.IsAlive && c.IsPlayer)
                     .ToList())
        {
            await GloryHelper.AddAsync(
                choiceContext, player, delta, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
