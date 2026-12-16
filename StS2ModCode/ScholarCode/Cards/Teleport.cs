using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 跃迁术（Teleport）——罕见技能：1 费，**法术**。抽 2（3）+智慧 张牌，然后升级 1 张手牌。
///
/// 抽牌数是**现算**的：合计 = CalculationBase(2，升级 +1) + CalculationExtra(1) × 智慧层数，
/// 卡面 `[blue]{CalculatedDraw:diff()}[/blue]`（蓝色 = 受智慧影响，与设计稿的 `*2*` 对应）。
///
/// 「升级 1 张手牌」走本体的 `CardSelectCmd.FromHandForUpgrade`（与「武装」同款），
/// 选牌时直接显示升级后的卡面预览；抽完牌后没有可升级的手牌就跳过（不会弹空界面）。
///
/// 作为法术牌，它参与透支/枯竭：`ScholarCard` 基类统一处理。
/// </summary>
public sealed class Teleport : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(2m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedDraw")
            .WithMultiplier((card, _) => card.IsCanonical ? 0m : WisdomOf(card))
    ];

    // hover 口径：法术牌统一只挂「枯竭」（基类），不额外挂「智慧」。
    public Teleport()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int draw = (int)((CalculatedVar)DynamicVars["CalculatedDraw"]).Calculate(null);
        if (draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, draw, owner);
        }

        if (PileType.Hand.GetPile(owner).Cards.Count == 0) return;

        // 照本体「武装」：升级选择走 FromHandForUpgrade，选牌时能看到升级后的卡面预览。
        // ⚠️ source 传 null（不传 this）：传 this 时「把选中的牌还回手牌」会延迟到
        // 本牌的 `InvokeExecutionFinished`；多段/暂停/第三方补丁干扰下这一步一旦错过，
        // 牌就会卡在升级预览里——飘在屏幕中间、不能使用，但模型仍在手牌（守藏照常触发）。
        // 传 null 让引擎在选牌结束当下就把牌还回手牌（书签/门道同口径，2026-12-06）。
        CardModel? chosen = await CardSelectCmd.FromHandForUpgrade(choiceContext, owner, null!);
        if (chosen is not null)
        {
            CardCmd.Upgrade(chosen);
            // 兜底：选牌收尾异常时把丢失的手牌节点补回来（同书签/门道）。
            HandSelectionSafety.RestoreMissingHandNodes(owner, [chosen]);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.CalculationBase.UpgradeValueBy(1m);
}
