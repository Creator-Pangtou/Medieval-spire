using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 剽窃的载体：**造成攻击伤害时，获得 <see cref="PowerModel.Amount"/> 层赃物**。
///
/// ## 挂 `AfterDamageGiven`（每次伤害事件）
/// 用户拍板"每次伤害事件都触发" → 多段攻击每段各给一次、群体攻击每个目标各给一次。
/// 原型是本体 `EnvenomPower`（"造成伤害时给中毒"）。
///
/// 三条必须的判据（照 `EnvenomPower` 抄）：
///  1. `dealer != Owner` → 早退（整场广播，队友/敌人打伤害也会叫到这里）；
///  2. `!props.IsPoweredAttack()` → 早退（中毒/灼烧这类非攻击来源不算"攻击伤害"）；
///  3. `result.UnblockedDamage &gt; 0` → 早退（**被完全格挡的攻击不该给赃物**）。
///
/// ⚠️ 用 `AfterDamageGiven` 而不是 `AfterDamageReceived`：**致死那一下不广播 Received**
/// （`CreatureCmd.Damage` 的 else 分支），而 Given 死没死都发、还刻意绕过了
/// `IterateCombatHookListeners` 的战斗结束守卫 —— 击杀的那一下也该算赃物。
///
/// 赃物加在**自己**身上（`Owner`），不是被打的目标 —— 它是玩家的战利品计数。
/// </summary>
public sealed class PlagiarizePower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每次触发获得的赃物层数（打出多张剽窃就叠上去）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        if (dealer != Owner) return;
        if (!props.IsPoweredAttack()) return;
        if (result.UnblockedDamage <= 0) return;

        //silent: true —— 赃物是常驻计数器，别每次伤害都闪一下"获得状态"。
        await PowerCmd.Apply<LootPower>(choiceContext, Owner, Amount, Owner, null, silent: true);
    }
}
