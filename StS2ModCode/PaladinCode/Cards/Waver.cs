using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 动摇（Waver）——0 费普通技能，固有、消耗。
/// 获得 6（8）点格挡；然后选择一个效果：获得 1（2）层荣耀，或失去 1（2）层荣耀。
///
/// 选择界面沿用「初阶光环」的 Token 卡二选一：两张 Token 只作展示，
/// 实际结算在 <see cref="OnPlay"/> 里按类型判断后走 <see cref="GloryHelper.AddAsync"/>。
/// </summary>
public sealed class Waver : PaladinCard
{
    /// <summary>卡面提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Innate, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new DynamicVar("Glory", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips => [GloryTip];

    public Waver()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 设计稿：先获得 6 点格挡，再二选一。
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is not { } combatState) return;

        CardModel gain = combatState.CreateCard<WaverGain>(Owner);
        gain.DynamicVars["Glory"].BaseValue = DynamicVars["Glory"].BaseValue;

        CardModel lose = combatState.CreateCard<WaverLose>(Owner);
        lose.DynamicVars["Glory"].BaseValue = DynamicVars["Glory"].BaseValue;

        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(
            choiceContext, [gain, lose], Owner);
        if (chosen is null) return;

        int amount = (int)DynamicVars["Glory"].BaseValue;
        if (chosen is WaverGain)
        {
            await GloryHelper.AddAsync(
                choiceContext, Owner.Creature, amount, Owner.Creature, this);
        }
        else if (chosen is WaverLose)
        {
            await GloryHelper.AddAsync(
                choiceContext, Owner.Creature, -amount, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["Glory"].UpgradeValueBy(1m);
    }
}
