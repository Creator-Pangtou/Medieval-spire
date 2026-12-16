using System;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Utils;

/// <summary>
/// 让**角色**声明自己的基础预谋上限。默认（不实现本接口）是 <see cref="Premeditation.DefaultMax"/>，
/// 盗贼实现为 4。
///
/// 用接口而不是"给 CharacterModel 加虚属性"——本体的 <c>CharacterModel</c> 是别人的类，
/// 模组加不了虚成员；接口还能让**将来第四个角色**直接声明自己的基础值，不必改解析器。
/// </summary>
public interface IPremeditationCharacter
{
    /// <summary>该角色的基础预谋上限（未加遗物/战斗内加成之前）。</summary>
    int BasePremeditation { get; }
}

/// <summary>
/// 让**遗物**声明它给预谋上限的加成。整场游戏有效（遗物是 run 级模型）。
///
/// 这是"上限可扩充"的**遗物那条路**：`Premeditation.Max` 会把玩家身上所有实现本接口的遗物
/// 加成求和。将来做"提升预谋槽上限"的遗物时，实现本接口即可，不用改解析器。
/// </summary>
public interface IPremeditationModifier
{
    /// <summary>该遗物提供的预谋上限加成（可正可负，最终会被夹到最低 2）。</summary>
    int PremeditationBonus { get; }
}

/// <summary>
/// 「预谋」资源的唯一真相来源（上限 / 当前值 / 增加）。
///
/// 设计要点（都是踩过的结论）：
///  - **上限不写存档**，而是**推导**出来：角色基础值 + Σ遗物加成 + 本场战斗的临时加成。
///    遗物可枚举、战斗内加成在 power 上，三项都拿得到，于是完全不必碰 `[SavedProperty]`
///    （那条路有"类型不在白名单就 JsonException → 过图永久黑屏"的坑）。
///  - **当前值存 power**（<see cref="PremeditationPower"/>）：随战斗状态同步、每场战斗自动重建，
///    且是"整叠消耗"范式的既有载体。
///  - **上限可增可减**，最终一律夹到 <see cref="MinimumMax"/> 以上（用户定的最低 2 点）。
/// </summary>
public static class Premeditation
{
    /// <summary>未实现 <see cref="IPremeditationCharacter"/> 的角色（即除盗贼外所有人）的基础上限。</summary>
    public const int DefaultMax = 2;

    /// <summary>上限的下限：无论怎么减都不会低于这个值（用户拍板"最低为2点"）。</summary>
    public const int MinimumMax = 2;

    /// <summary>每点预谋使攻击伤害提高的比例。4 点 = +100%（线性叠加，见 <see cref="PremeditationPower"/>）。</summary>
    public const decimal DamagePerPoint = 0.25m;

    /// <summary>该玩家此刻的预谋**上限**（角色基础 + 遗物 + 本场战斗临时加成，夹到最低 2）。</summary>
    public static int Max(Player? player)
    {
        if (player is null) return MinimumMax;

        int baseMax = player.Character is IPremeditationCharacter themed
            ? themed.BasePremeditation
            : DefaultMax;

        int relicBonus = player.Relics.OfType<IPremeditationModifier>().Sum(r => r.PremeditationBonus);

        //战斗内的临时加成（"某张卡本场战斗内提升上限"那条路）挂在 PremeditationSlotsPower 上，
        //它随战斗重建/回收，所以天然每场战斗重置。
        int combatBonus = player.Creature?.GetPower<PremeditationSlotsPower>()?.Amount ?? 0;

        return Math.Max(MinimumMax, baseMax + relicBonus + combatBonus);
    }

    /// <summary>该玩家此刻的预谋**当前值**（没有 power 就是 0）。</summary>
    public static int Current(Player? player)
        => player?.Creature?.GetPower<PremeditationPower>()?.Amount ?? 0;

    /// <summary>当前值是否已达上限（用于卡面/提示判断）。</summary>
    public static bool IsFull(Player? player) => Current(player) >= Max(player);

    /// <summary>
    /// 把某个预谋值换算成「攻击伤害提高百分之多少」的**整数**百分比，供 UI（头顶槽的 hover 提示）显示。
    ///
    /// 抽出来是为了让 `0.25` 只存在于 <see cref="DamagePerPoint"/> 一处 ——
    /// 头顶那条槽的提示文案与 <see cref="Powers.PremeditationPower"/> 的倍率必须同源，
    /// 否则改了倍率会出现"提示说 +25%、实际是别的"。
    ///
    /// ⚠️ 返回 **int** 不是 decimal：`decimal` 会**保留尾零**，
    /// `0.75m * 100m` 算出来是 `75.00`，直接进文案会显示成「提高75.00%」。
    /// </summary>
    public static int BonusPercentFor(int points) => (int)(points * DamagePerPoint * 100m);

    /// <summary>
    /// 增加预谋当前值，**自动钳到上限**（超出部分丢弃），并把"已揭示"标记挂上。
    ///
    /// 卡牌加预谋一律走这里，不要自己 `PowerCmd.Apply` —— 钳上限的逻辑只写一份。
    /// `amount` 非正时什么都不做（也避开"0 层 power 挂不上"那条引擎行为）。
    /// </summary>
    public static async Task GainAsync(PlayerChoiceContext choiceContext, Player player, int amount)
    {
        if (amount <= 0) return;

        int delta = Math.Min(amount, Max(player) - Current(player));

        //先挂"已揭示"标记：即便这一加因为满上限变成 0，玩家也确实"打出过预谋牌"了，
        //非盗贼角色的预谋槽应当就此现身。
        await UnlockAsync(choiceContext, player);

        //「精心谋划」冻结期间：当前值一点不动（溢出部分也就直接丢掉）。
        //注意标记那一步**不跳过** —— 它改的不是预谋值，而是"本场战斗接触过预谋"这个事实。
        if (PremeditationLockPower.IsActive(player.Creature)) return;

        if (delta <= 0) return;
        //silent: true —— 预谋的 power 是隐藏的，别播"获得状态"的提示音/特效。
        await PowerCmd.Apply<PremeditationPower>(choiceContext, player.Creature, delta, player.Creature, null, silent: true);
    }

    /// <summary>
    /// 标记"本场战斗接触过预谋"（幂等）。**打出任何带「预谋」关键词的牌**都会调到这里
    /// （见 <c>ThiefCard.AfterCardPlayed</c>），非盗贼角色的头顶分段槽靠它显隐。
    ///
    /// 为什么不靠"预谋 power 还在不在"判断：层数归零的 power 会被引擎移除，
    /// 打出一发攻击清空后槽就会消失，与"本场战斗内常驻"的设计不符。
    /// </summary>
    public static async Task UnlockAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature is not { } creature || creature.CombatState is null) return;
        if (creature.GetPower<PremeditationRevealPower>() is not null) return;
        await PowerCmd.Apply<PremeditationRevealPower>(choiceContext, creature, 1m, creature, null, silent: true);
    }

    /// <summary>
    /// 上限下降后把当前值钳回上限（超出部分扣掉）。
    /// 目前没有"降上限"的来源（遗物/战斗内加成都是只增），留给将来用。
    /// </summary>
    public static async Task ClampToCapAsync(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature is not { } creature) return;
        if (creature.GetPower<PremeditationPower>() is not { } power) return;

        //冻结期间也不动（"预谋值不会发生变化"是这一回合里的全局规则，扣减同样算变化）。
        if (PremeditationLockPower.IsActive(creature)) return;

        int over = power.Amount - Max(player);
        if (over > 0) await PowerCmd.ModifyAmount(choiceContext, power, -over, null, null, silent: true);
    }

    /// <summary>
    /// 把当前值**整叠花掉**，并返回**花掉之前的当前值**（「物尽其用」：失去所有预谋值换等量工具）。
    ///
    /// ⚠️ **返回值必须在扣减之前读**：冻结（「精心谋划」）期间扣减会被拦下，但"本来有多少点"
    /// 这个事实与冻结无关 —— 调用方要照这个数发收益，所以"读"和"扣"这两件事由本方法一起保证顺序。
    /// （设计稿专门注明：打出过精心谋划时，「物尽其用」仍要正确给出工具牌。）
    ///
    /// 冻结期间**不扣** —— "一回合内预谋值不会发生变化"是这一回合的全局规则，
    /// 与 <see cref="ClampToCapAsync"/>、攻击牌清空走的是同一道闸。
    /// </summary>
    public static async Task<int> SpendAllAsync(PlayerChoiceContext choiceContext, Player player)
    {
        int points = Current(player);
        if (points <= 0) return 0;
        if (player.Creature is not { } creature) return points;
        if (PremeditationLockPower.IsActive(creature)) return points;
        if (creature.GetPower<PremeditationPower>() is not { } power) return points;

        await PowerCmd.ModifyAmount(choiceContext, power, -power.Amount, null, null, silent: true);
        return points;
    }
}
