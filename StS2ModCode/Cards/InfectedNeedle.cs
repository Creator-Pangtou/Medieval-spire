using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 染疫飞针（Infected Needle）——0 费攻击，稀有卡。
/// 造成 2（3）点伤害，给予 2（3）层瘟疫。每当自身失去生命值或回复生命值时，将此牌放回手牌。
/// 常驻「保留」：回合结束不被弃掉（配合回手效果长期留在手牌）。
/// 回手循环由卡牌自身监听 <c>AfterCurrentHpChanged</c> 实现（战斗中的卡都是 hook 监听者，血针同款）。
/// 本处只用 delta≠0 当**触发信号**、不取数值，所以"溢出算不算"与它无关；
/// 需要数值的那几处（血铠/血针/注射器）统一**计入溢出**，见 BloodArmorPower 的说明。
/// </summary>
public sealed class InfectedNeedle : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new PowerVar<PlaguePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    //常驻关键词（不是升级才给）：回合结束时保留在手牌。
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Retain];

    public InfectedNeedle()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await PowerCmd.Apply<PlaguePower>(choiceContext, target, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
    }

    /// <summary>
    /// 每当自身失去生命值或回复生命值（delta != 0），把此牌放回手牌。
    /// 只在牌不在手牌时触发；不在任何战斗堆（已消耗/移除）则不加回。
    /// </summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (creature != Owner.Creature || delta == 0m) return;
        if (Pile?.Type == PileType.Hand) return;
        //只在牌仍处于战斗堆（抽/弃/消耗）时回手；被消耗的牌不再回来。
        if (Pile == null || !Pile.IsCombatPile || Pile.Type == PileType.Exhaust) return;

        await CardPileCmd.Add(this, PileType.Hand);
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 2→3；疫病 2→3。
        DynamicVars.Damage.UpgradeValueBy(1m);
        DynamicVars["PlaguePower"].UpgradeValueBy(1m);
    }
}
