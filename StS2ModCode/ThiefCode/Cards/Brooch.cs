using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 胸针（Brooch）—— 罕见工具 token：0 费**能力**，获得 2（3）层覆甲。由「一应俱全」放入手牌。
///
/// 覆甲用**本体的 <see cref="PlatingPower"/>**："每回合结束时获得等量格挡，回合开始时层数 -1"
/// （本体「岩石铠甲」「永恒铠甲」给的就是它，英文 Plating、中文覆甲 —— 已从本体 pck 的
/// `PLATING_POWER` 词条核实过配对关系）。
///
/// ⚠️ 它是**每回合都结算**的持续收益，跟荆棘那种"被动反伤"不同：一应俱全一次发六件工具时，
/// 这一件的收益要跨回合才回本。
/// </summary>
public sealed class Brooch : ThiefTool
{
    /// <summary>覆甲层数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string PlatingKey = "Plating";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PlatingKey, 2m)
    ];

    /// <summary>覆甲是本体 power 不是关键词，卡面 hover 自己挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    public Brooch()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<PlatingPower>(
            choiceContext, Owner.Creature, DynamicVars[PlatingKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：2 → 3（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[PlatingKey].UpgradeValueBy(1m);
    }
}
