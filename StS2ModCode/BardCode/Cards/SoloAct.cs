using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 独角戏（Solo Act）——1 费能力（稀有）。
/// 每当你打出乐曲牌，获得 2 点格挡。
///
/// 效果全在 <see cref="SoloActPower"/> 里，这张卡只负责施加。
///
/// 描述里提到「乐曲」，但**不拥有**这个关键词（这张牌只监听它、自己不自动打出），
/// 所以只挂 hover，不写进 CanonicalKeywords——否则卡框会带上乐曲的各种表现。
///
/// 升级**不加数值**，改为获得「固有」（<see cref="OnUpgrade"/> 里 AddKeyword）：
/// 从"每张乐曲多给一点"变成"开局必上手"，是上手率的升级而不是数值升级。
/// </summary>
public sealed class SoloAct : BardCard
{
    /// <summary>与 power 层数同名，描述里用 {SoloActPower:diff()} 显示。</summary>
    private const string AmountKey = "SoloActPower";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SoloActPower>(2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public SoloAct()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<SoloActPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：加「固有」（每次获得的格挡不变，固定 2 点）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
