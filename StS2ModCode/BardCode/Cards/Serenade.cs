using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 小夜曲（Serenade）——0 费技能（普通）。**乐曲**。**降调**：获得 1（2）点能量。消耗。
///
/// 给能量的写法照「新章」：能量存 <c>EnergyVar</c>，打出走 <c>PlayerCmd.GainEnergy</c>
/// （多人同步命令，别直接改 PlayerCombatState.Energy）。
///
/// 三个关键词都是**真拥有**：
///  · **乐曲**——抽到时自动打出（不付能量，但 EnergyValue 仍是牌面费用 0，所以
///    "上一张牌的费用"记的是 0，下一张牌很容易构成升调）；
///  · **降调**——本牌费用低于上一张时给能量，会亮蓝环、也吃合奏形态的额外触发；
///  · **消耗**——内置关键词，游戏自动追加，描述里不用写。
///
/// ⚠️ 它是 0 费：自动打出时在升调/降调链里记的是 **0**，所以 0 费之后接 1 费必然升调。
/// 这是设计上想要的节奏感（小夜曲垫底、后面接什么都是升调），不是副作用。
/// </summary>
public sealed class Serenade : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, BardKeywords.Downbeat, CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public Serenade()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
        });
    }

    /// <summary>滑弦强制触发：降调 = 获得能量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Downbeat) return;

        await PlayerCmd.GainEnergy(DynamicVars.Energy.IntValue, Owner);
    }

    /// <summary>升级：能量 1 → 2（设计稿里的 `e（ee）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Energy.UpgradeValueBy(1m);
    }
}
