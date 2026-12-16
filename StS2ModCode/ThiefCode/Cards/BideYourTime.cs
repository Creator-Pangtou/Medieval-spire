using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 伺机待发（Bide Your Time）—— 罕见技能：**本回合你打出的下一张卡牌耗能减少 e**。
/// **升级版：你的下两张牌耗能减少 e**（2026-10-12 作者重做 —— 升级不再加大减免量，
/// 而是**多给一层**，每层仍是 −1，见 <see cref="BideYourTimePower"/> 的层数口径）。
///
/// 减费由 <see cref="BideYourTimePower"/> 承载（设计稿明确写了"获得 1 个 power"）：
/// 费用修改必须走 power 的 `TryModifyEnergyCostInCombat` 钩子，才能**在卡面上就显示成降价后的费用**
/// （照抄本体 `FreeAttackPower` 那套写法）—— 如果改成"打出时才扣"，玩家看到的还是原价，
/// 而且能量不够时根本点不动那张牌。
///
/// ## 两个变量分工不同（别合并）
///  · `Energy`（`EnergyVar`，**恒为 1**）：只为卡面那句 `{Energy:energyIcons()}` 渲染能量图标
///    —— 本体 `EnergyIconsFormatter` 会检查类型，不是 `EnergyVar` 就渲染不出来、卡面会印出源码；
///    每张牌减多少是固定的 1，所以它**不随升级变化**。
///  · `Count`（普通 `DynamicVar`，1 → 2）：**给 power 的层数** = 能吃减免的牌数 —— 升级 +1。
/// 升级后卡面文案用 `{IfUpgraded:show:两|一}` 换成"下两张牌"（见本地化）。
///
/// **本牌自身费用恒为 0**；减费由 power 那边夹到"不低于 0"。
/// </summary>
public sealed class BideYourTime : ThiefCard
{
    /// <summary>{Energy:energyIcons()} 的宿主 key —— 必须叫 "Energy" 且是 EnergyVar（见类注释）。</summary>
    private const string EnergyKey = "Energy";

    /// <summary>给 power 的层数 = 能吃减免的牌数（基础 1，升级 2）。</summary>
    private const string CountKey = "Count";

    /// <summary>每张牌固定减 1（图标宿主；与 power 里的 <c>ReductionPerStack</c> 同义）。</summary>
    private const decimal EnergyPerCard = 1m;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1),
        new DynamicVar(CountKey, 1m)
    ];

    public BideYourTime()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<BideYourTimePower>(
            choiceContext, Owner.Creature, DynamicVars[CountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：给 power 的层数 1 → 2（下两张牌各 −1）；每层减免量恒为 <see cref="EnergyPerCard"/>。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[CountKey].UpgradeValueBy(1m);
    }
}
