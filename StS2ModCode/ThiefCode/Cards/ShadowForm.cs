using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗影形态（Shadow Form）—— 稀有能力：3 费。
/// 打出时获得 **99 点预谋**（预谋上限只有 4，实际效果就是"直接顶满"）；
/// 之后**在你的回合结束时，给予所有敌人 2（3）层弱点**（层数由 <see cref="ShadowFormPower"/> 承载）。
///
/// 2026-11-16 作者改版：移除了旧的"预谋溢出 → 获得力量"与 `预谋4（99）` 的升级差异，
/// 升级现在只把弱点 2 → 3。
/// </summary>
public sealed class ShadowForm : ThiefCard
{
    /// <summary>卡面「预谋99」变量（标准写法：`[gold]预谋[/gold]{Premeditation:diff()}`；固定 99，升级不变）。</summary>
    private const string PremeditationKey = "Premeditation";

    /// <summary>打出时获得的预谋（顶满上限）。</summary>
    private const decimal PremeditationAmount = 99m;

    /// <summary>卡面的弱点层数变量（基础 2、升级 3）。</summary>
    private const string WeakpointKey = "WeakpointPower";

    public ShadowForm()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PremeditationKey, PremeditationAmount),
        new PowerVar<WeakpointPower>(2m)
    ];

    /// <summary>卡面提到「预谋」「弱点」→ 分别挂关键词 / power 的 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PremeditationTip,
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //先挂 power（层数 = 每回合结束时给全体敌人的弱点层数），再加预谋。
        await PowerCmd.Apply<ShadowFormPower>(
            choiceContext, Owner.Creature, DynamicVars[WeakpointKey].BaseValue, Owner.Creature, this);

        await Premeditation.GainAsync(
            choiceContext, Owner, (int)DynamicVars[PremeditationKey].BaseValue);
    }

    /// <summary>升级：弱点 2 → 3（预谋固定 99）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[WeakpointKey].UpgradeValueBy(1m);
    }
}
