using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 传播（Spread）——1 费技能，普通卡。
/// 获得 6（8）点格挡；给予所有敌人 4（5）层疫病（2026-12-02 作者重做：
/// 由「攻击 + 自身中毒」改回「格挡 + 全体疫病」）。
///
/// ⚠️ 改类型时**必须同步加上 <c>GainsBlock</c>**：它声明这张牌会获得格挡
/// （卡面挂"格挡"说明、灵巧附魔可作用）。
/// </summary>
public sealed class Spread : StS2Card
{
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(6m, ValueProp.Move),
        new PowerVar<PlaguePower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public Spread()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MedievalSpire.CardEffects.CyanPlague.Entry.Cast(this);
        if (Owner is not { } owner) return;

        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        if (CombatState is not { } combatState) return;
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<PlaguePower>(
                choiceContext, enemy, DynamicVars["PlaguePower"].BaseValue, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：格挡 6→8；疫病 4→5。
        DynamicVars.Block.UpgradeValueBy(2m);
        DynamicVars["PlaguePower"].UpgradeValueBy(1m);
    }
}
