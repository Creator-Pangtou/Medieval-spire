using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Patches;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Utils;

using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 抹油针（Grease Needle）——1 费技能，罕见卡。
/// 给予目标 4 层易伤和 2 层润滑；升级后获得保留（层数固定，不随升级变化）。可对任意目标（含自己）使用。
/// ⓘ 多人模式下润滑也**严格按卡面给 2 层**（润滑照抄原版滑溜、开着"给敌人自动缩放"的开关，见 OnPlay 注释）；
///   易伤没有这个开关，不受影响。
/// </summary>
public sealed class GreaseNeedle : StS2Card
{
    private const string _slipperyKey = "LubricatePower";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VulnerablePower>(4m),
        new PowerVar<LubricatePower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<LubricatePower>()
    ];

    //可对任意目标使用（敌人/自身/队友）。
    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Anyone];

    public GreaseNeedle()
        : base(1, CardType.Skill, CardRarity.Uncommon, CustomTargetType.Anyone)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //任意目标卡：目标丢失时兜底自动选第一个敌人（同猛毒，2026-12-06）。
        if (ResolveAnyoneTarget(cardPlay.Target, "抹油针") is not { } target) return;

        await SafeAnim.Trigger(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
        await PowerCmd.Apply<VulnerablePower>(choiceContext, target, DynamicVars["VulnerablePower"].BaseValue, Owner.Creature, this);

        //润滑：**按卡面值**精确施加。多人模式下引擎会把"施加到敌人身上"的 power 层数自动放大
        //（× 玩家数 × 幕系数）—— 润滑照抄原版滑溜、正好开着这个开关，对敌人用这张牌会白送层数。
        //（易伤（VulnerablePower）没有这个开关，不需要处理。）
        using (PowerMultiplayerScaling.Suppress<LubricatePower>())
        {
            await PowerCmd.Apply<LubricatePower>(choiceContext, target, DynamicVars[_slipperyKey].BaseValue, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留（易伤固定 4 层，不再随升级增加）。
        AddKeyword(CardKeyword.Retain);
    }
}
