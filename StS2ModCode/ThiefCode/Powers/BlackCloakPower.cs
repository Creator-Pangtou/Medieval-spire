using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 黑色斗篷的载体：**每当预谋值变化时，获得 <see cref="PowerModel.Amount"/> 点格挡**。
///
/// ## 为什么能听到"预谋值变化"
/// 预谋的当前值是 <see cref="PremeditationPower"/> 的层数，任何增减都走 `PowerCmd.ModifyAmount`
/// → 广播 `AfterPowerAmountChanged`。原型是本体 `ShroudPower`（"当灾厄值变化时获得格挡"）。
///
/// ## 三条判据
///  1. `amount == 0m` 早退（没变就不算"变化"）；
///  2. `power is not PremeditationPower` 早退（整场广播，所有 power 的变化都会叫到这里）；
///  3. `power.Owner != Owner` 早退（只看自己头上的预谋）。
///
/// ⚠️ **不能靠 `applier` 过滤**：预谋被清空（打出攻击牌）时传的 `applier` 是 **null**
/// （`PremeditationPower.AfterCardPlayed` 里 `ModifyAmount(..., -Amount, null, null)`），
/// 本体那些 `applier == Owner` 的写法在这里不成立。
///
/// ## 设计口径：**"变化"含减少**
/// 用户/设计稿写的是"每当预谋值**变化**"，所以**不加符号过滤** —— 打出攻击牌把预谋清空那一下
/// 也会给格挡（而且是给得最多的一次）。这是刻意的，不是漏写。
/// （对照：本体 `ViciousPower` 写的是 `if (!(amount &lt;= 0m))`，那是"只认增加"。）
///
/// ## 两个已知边界
///  · 战斗结算窗口内 `PowerCmd.ModifyAmount` 会直接 `return 0` 不广播，所以最后一次清空不触发；
///  · 本能力自己不产生预谋，没有递归风险；但将来若加"格挡→加预谋"的联动要小心成环。
/// </summary>
public sealed class BlackCloakPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每次触发获得的格挡量。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (amount == 0m) return;
        if (power is not PremeditationPower) return;
        if (power.Owner != Owner) return;

        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null);
    }
}
