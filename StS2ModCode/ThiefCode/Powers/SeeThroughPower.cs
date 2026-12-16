using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 看破的载体：**每消耗 4 点预谋值，就给予所有敌人 1 层弱点**。
///
/// ## 怎么听见"预谋被消耗"
/// 与 <see cref="BlackCloakPower"/> 同一个钩子（<c>AfterPowerAmountChanged</c>），但筛的是**减少**：
/// `amount &lt; 0` 的那几次就是消耗。预谋的消耗有两个来源，本 power **都算**：
///  1. 打出攻击牌后的整叠清空（最主要的那条）；
///  2. <see cref="PremeditationPower"/> 被别的效果直接扣减。
/// 而"加预谋"（`amount &gt; 0`）一律跳过 —— 所以它是"用掉多少就攒多少"，不是"变动多少"。
///
/// ⚠️ **别指望 `applier` 判据**：预谋清空时传的 `applier` 是 null（见 BlackCloakPower 的注释）。
///
/// ## 计数：本实例独立、跨回合累计、余数保留
///  · `PowerInstanceType.Instanced` —— 打第二张看破会**再挂一个各数各的实例**（设计稿原话：
///    "power计数类似于自动化和环绕轨道，开两张会出现两个计数power"），两个实例各自数各自的 4 点；
///  · 计数放在 <c>InitInternalData()</c> 给的那个**随实例走**的 <c>Data</c> 里（同吟游 LingeringEchoPower）；
///  · 余数**保留**：消耗 6 点 = 触发 1 次 + 剩 2 点留着（不是清零重来）。
///
/// ## 图标上的数字 = **还差几点** —— 逐条对齐本体 `OrbitPower`（2026-10-13 修"负值"事故后）
/// 本体 `OrbitPower` 的三条硬写法（照抄，别再改回旧式）：
///  ① **累计计数器只增不清零**（`energySpent`），另配一个 `triggerCount` 记账，
///     触发次数 = `累计 / Threshold - 已触发`（整除差）——不是"边触发边把计数器减掉"；
///  ② **`DisplayAmount` 取模**：`Threshold - 累计 % Threshold` → 值域恒 **1~4**，**永远不会越界**；
///  ③ **`InvokeDisplayAmountChanged()` 放在所有更新与触发之后**（本体就是最后一行）。
/// ⚠️ 旧实现踩的正是 ②③：`DisplayAmount = Threshold - consumed`、且扣减后**立刻**通知 ——
/// 一次大额扣减（打出攻击牌时预谋整叠清空，动辄 6 点以上）会让 UI 读到 `4 - 6 = -2`，
/// 而 while 循环减完**不再通知** → **负值一直挂在图标上**（2026-10-13 玩家报）。
/// 现在恒 1~4：刚挂上/刚触发完显示 **4**（还要 4 点），攒到 3 点显示 **1**。
/// 层数在这个设计里没有意义（每次固定 1 层弱点），数字变化要 `InvokeDisplayAmountChanged()`，
/// 否则图标不刷新。
///
/// ## 一个刻意的时序：弱点在这一下**之后**才上
/// 伤害在 `OnPlay` 里结算，而预谋的清空发生在出牌之后的 `AfterCardPlayed` 广播里 ——
/// 所以"打出攻击牌 → 清空预谋 → 上弱点"这条链里，**那一次攻击吃不到刚上的弱点**，
/// 收益落在**下一次**攻击上。设计稿没写时序，这里取"引擎既有节奏"（不改 <see cref="PremeditationPower"/>
/// 的清空时机），免得为一张牌去动核心机制的结算位置。
/// </summary>
public sealed class SeeThroughPower : ThiefPower
{
    /// <summary>消耗多少点预谋触发一次（设计稿写死 4）。</summary>
    private const int Threshold = 4;

    /// <summary>每次触发给多少层弱点（设计稿写死 1）。</summary>
    private const decimal WeakpointPerTrigger = 1m;

    /// <summary>
    /// 随实例走的内部计数（同 LingeringEchoPower：InitInternalData + GetInternalData）。
    /// 字段形状照本体 OrbitPower 的 `energySpent` / `triggerCount`：**累计值只增不清零**，
    /// 触发次数靠"已触发"记账算差值（见类注释 ①）。
    /// </summary>
    private class Data
    {
        /// <summary>本实例累计被消耗的预谋（**只增**；取模后才是"攒到第几点"）。</summary>
        public int consumed;

        /// <summary>本实例已经触发过多少次（用来算 `consumed / Threshold` 的增量）。</summary>
        public int triggerCount;
    }

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数无意义（每次固定 1 层弱点），但 Counter 才能让图标常驻显示。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>每次打出各挂一个独立计数的实例（见类注释）。</summary>
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>
    /// 图标上显示"**还差几点**才触发下一次"（不是层数，也不是"已攒多少"）——
    /// **逐字照本体 `OrbitPower`**：`4 - energySpent % 4`。取模之后值域恒 **1~4**
    /// （4 = 还要 4 点），**累计值再大也不会显示负数**（旧式 `Threshold - consumed`
    /// 在大额扣减时会读成 -2，见类注释 ②）。
    /// </summary>
    public override int DisplayAmount => Threshold - GetInternalData<Data>().consumed % Threshold;

    protected override object InitInternalData() => new Data();

    /// <summary>描述里同时提到「预谋」与「弱点」→ 两条 hover 都挂（自定义关键词不自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation),
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        //只认"减少"（= 消耗）；增加与 0 变化都跳过。
        if (amount >= 0m) return;

        //整场广播：只看自己头上的预谋值。
        if (power is not PremeditationPower) return;
        if (power.Owner != Owner) return;

        Data data = GetInternalData<Data>();
        data.consumed += (int)(-amount);

        //触发次数照本体 OrbitPower：**整除差**（累计 / 4 - 已触发过几次）。
        //比 while 减法好在：累计值永不被改小，"还差几点"永远由取模得到（见类注释 ①②）。
        int triggers = data.consumed / Threshold - data.triggerCount;
        if (triggers > 0)
        {
            for (int i = 0; i < triggers; i++)
            {
                await TriggerAsync(choiceContext);
            }

            data.triggerCount += triggers;
        }

        //⚠️ 通知放在**所有更新与触发之后**（本体 OrbitPower 就是最后一行）：
        //放前面会让 UI 在"累计值还没被记账消化"的中间态读到越界的显示值。
        InvokeDisplayAmountChanged();
    }

    /// <summary>触发一次：把所有敌人各上一层弱点。敌人列表先快照（遍历中可能有人死掉，照抄 SandToss）。</summary>
    private async Task TriggerAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner.CombatState is not { } combatState) return;

        List<Creature> enemies = [.. combatState.HittableEnemies];
        if (enemies.Count == 0) return;

        await PowerCmd.Apply<WeakpointPower>(choiceContext, enemies, WeakpointPerTrigger, Owner, null);
    }
}
