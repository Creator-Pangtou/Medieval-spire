using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 剽窃（Plagiarize）——稀有能力：**造成攻击伤害时，获得 3（4）层赃物**。
///
/// 卡是壳，逻辑在 <see cref="PlagiarizePower"/>：层数 = **每次触发**获得的赃物层数，
/// 打出两张就是每次 +6（升级后 +8）。
///
/// 「赃物」是这张卡引入的新机制（见 <see cref="LootPower"/>）：战斗结束后每层换成 1 金币奖励。
/// 悬停说明用 `HoverTipFactory.FromPower` 挂那个 power，玩家 hover 卡面就能读到"赃物是干嘛的"。
/// </summary>
public sealed class Plagiarize : ThiefCard
{
    /// <summary>描述里 <c>{Loot}</c> 占位符的名字（值 = 每次触发获得的层数）。</summary>
    private const string LootKey = "Loot";

    public Plagiarize()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(LootKey, 3m)
    ];

    /// <summary>把「赃物」的规则（战利品→金币）做成卡面 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LootPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlagiarizePower>(
            choiceContext, Owner.Creature, DynamicVars[LootKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：每次获得的赃物 3 → 4（设计稿的 `3（4）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[LootKey].UpgradeValueBy(1m);
    }
}
