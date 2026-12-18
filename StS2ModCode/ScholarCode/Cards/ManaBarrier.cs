using MedievalSpire.CardEffects;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔力屏障（Mana Barrier）——普通技能，**法术**：3 费，
/// **获得 4（5）+智慧 点格挡 3 次**，获得 **1 层残影**（Blur，固定不吃智慧）。
/// （2026-11-29 作者改：原来是"12（16）+智慧 格挡一次"，改为 4（5）格挡三段；
/// 每段各自结算一次 `GainBlock`，所以敏捷与"获得格挡"类钩子都会按三次算。）
///
/// 只有格挡是蓝色（受智慧影响，走 `CalculatedBlock`）；
/// 残影固定 1 层（设计稿 2026-11-25 改：不再随智慧增加），文案里是白字、没有 :diff。
/// 升级只抬每段格挡的基础值（4→5，+1）。
/// </summary>
public sealed class ManaBarrier : ScholarCard
{
    /// <summary>格挡段数（设计稿"3次"，固定不升级）。</summary>
    private const int BlockHits = 3;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(4m),
        new CalculationExtraVar(1m),
        new CalculatedBlockVar(ValueProp.Move).WithMultiplier(WisdomMultiplier),
        new DynamicVar("Blur", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromPower<BlurPower>()]);

    public ManaBarrier()
        : base(3, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        decimal block = ((CalculatedVar)DynamicVars["CalculatedBlock"]).Calculate(null);
        var layers = new CombatFlourish.BarrierLayers();
        for (int i = 0; i < BlockHits && block > 0m; i++)
        {
            if (await CreatureCmd.GainBlock(owner.Creature, block, ValueProp.Move, cardPlay, fast: i > 0) > 0)
                layers.Light(owner.Creature);
        }

        //残影固定 1 层（设计稿 2026-11-25：不再受智慧影响）。
        decimal blur = DynamicVars["Blur"].BaseValue;
        if (blur > 0m)
        {
            await PowerCmd.Apply<BlurPower>(choiceContext, owner.Creature, blur, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(1m);

    private static decimal WisdomMultiplier(CardModel card, Creature? _)
        => card.IsCanonical ? 0m : WisdomOf(card);
}
