using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 充分准备（Well Prepared）——罕见技能：0 费，**获得 2（3）点能量，再获得 2（3）点预谋**。**消耗**。
/// **升级只抬这两个数字，不给保留**（2026-10-12 作者去掉；设计稿里原来那个「（保留）」作废）。
///
/// 2026-10-11 按设计稿调整（原文：`0费技能：（保留）。获得ee（eee）。预谋2（3）。消耗。`）——
/// 改前是"固定预谋 4、升级只给保留"，现在两条收益都随升级 +1。
///
/// 盗贼的"开局蓄力"牌：0 费反而倒赚 2 点能量，代价是消耗掉、且要占一张手牌位。
/// 升级给保留之后可以跨回合留着等时机。
///
/// 加预谋走 <see cref="Premeditation.GainAsync"/> —— 钳上限与"已揭示"标记都在它里面。
/// 注意上限只有 4 时它会**钳到 4**（多出来的丢掉）；配合「目光长远」这类提升上限的牌才吃满收益。
/// </summary>
public sealed class WellPrepared : ThiefCard
{
    /// <summary>`{Energy:energyIcons()}` 的宿主 —— **必须叫 "Energy" 且类型是 `EnergyVar`**，
    /// 否则那个占位符解析不出来、会把源码原样印在卡面上（详见 <see cref="SleightOfHand"/> 的类注释）。</summary>
    private const string EnergyKey = "Energy";

    /// <summary>获得的预谋当前值（基础 2，升级 3）—— 设计稿的 `预谋2（3）`。</summary>
    private const string PremeditationKey = "Premeditation";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public WellPrepared()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(2),
        new DynamicVar(PremeditationKey, 2m)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //能量走 PlayerCmd.GainEnergy（它过 Hook.ModifyEnergyGain；别直接调 PlayerCombatState，同「思索」）。
        await PlayerCmd.GainEnergy(DynamicVars[EnergyKey].BaseValue, Owner);
        await Premeditation.GainAsync(choiceContext, Owner, (int)DynamicVars[PremeditationKey].BaseValue);
    }

    /// <summary>升级：能量 2→3、预谋 2→3（**不再给保留** —— 作者 2026-10-12 去掉）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[EnergyKey].UpgradeValueBy(1m);
        DynamicVars[PremeditationKey].UpgradeValueBy(1m);
    }
}
