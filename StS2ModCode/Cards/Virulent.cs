using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.StS2ModCode.Utils;

using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 猛毒（Virulent）——1 费技能。
/// 给予目标 3 层中毒、3 层疫病、3 层灾厄(Doom)。
/// 可施加给任意目标——敌人或自己（CustomTargetType.Anyone）。
/// 升级：所有 debuff 层数均变为 4。
/// </summary>
[Pool(typeof(PlagueDoctorCardPool))]
public sealed class Virulent : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<PoisonPower>(3m),
        new PowerVar<PlaguePower>(3m),
        new PowerVar<DoomPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PoisonPower>(),
        HoverTipFactory.FromPower<PlaguePower>(),
        HoverTipFactory.FromPower<DoomPower>()
    ];

    //可对任意目标使用（敌人/自身/队友）。
    public override IEnumerable<CardKeyword> CanonicalKeywords => [PlagueDoctorKeywords.Anyone];

    public Virulent()
        : base(1, CardType.Skill, CardRarity.Basic, CustomTargetType.Anyone)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //任意目标（含自己）。引擎的部分输入路径会把自定义目标类型当成"无目标卡"以 null 打出
        //（2026-12-06 安卓玩家日志：`playing card STS2MOD-VIRULENT (no target)`），
        //这里兜底自动选第一个敌人，而不是让整张牌白打。
        if (ResolveAnyoneTarget(cardPlay.Target, "猛毒") is not { } target) return;

        //施法动画 best-effort：动画/音效异常不能把后面的减益一起吞掉（2026-12-06 排查结论）。
        await SafeAnim.Trigger(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        var poison = await PowerCmd.Apply<PoisonPower>(choiceContext, target, DynamicVars.Poison.BaseValue, Owner.Creature, this);
        var plague = await PowerCmd.Apply<PlaguePower>(choiceContext, target, DynamicVars["PlaguePower"].BaseValue, Owner.Creature, this);
        var doom = await PowerCmd.Apply<DoomPower>(choiceContext, target, DynamicVars.Doom.BaseValue, Owner.Creature, this);

        //三种减益全部被豁免（人工制品层数够吞三次 / 目标不可接受状态）：留痕，便于玩家反馈时定位。
        if (poison is null && plague is null && doom is null)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 猛毒的三种减益全部未生效（目标={target.Name}，可能被人工制品/免疫拦下）");
        }
    }

    protected override void OnUpgrade()
    {
        //升级：中毒/疫病/灾厄 各 3→4。
        DynamicVars.Poison.UpgradeValueBy(1m);
        DynamicVars["PlaguePower"].UpgradeValueBy(1m);
        DynamicVars.Doom.UpgradeValueBy(1m);
    }
}