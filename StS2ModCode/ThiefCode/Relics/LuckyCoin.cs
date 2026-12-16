using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 幸运币（Lucky Coin）——盗贼的**起始遗物**（Starter 稀有度）。
///
/// 效果（用户最终定的文案：`战斗开始时，预谋1。打出非黑色牌后，预谋1。`）：
///   · 战斗开始时，获得 1 点预谋。
///   · **打出非黑色牌后**，获得 1 点预谋（"后"是刻意的，见下面 AfterCardPlayedLate 那段）。
///
/// ## "黑色"的判据
/// 盗贼的主题色是**黑**（像万智牌的颜色轮：每个职业一个色），所以"黑色牌"= **盗贼自己的牌**。
/// "非黑色牌"= **其他职业牌 + 无色牌**（用户圈定的口径）。
///
/// ⚠️ 判据**不写在这个文件里**，统一走 <see cref="CardUsability.IsNonBlack"/>（2026-10-11 改）。
/// 原来自写的 <c>card.Pool == 盗贼卡池</c> 看着等价，实则**读不到先古牌「夜之化身」的改写**
/// （它把"非黑色"整体改成"所有牌都视为非黑色"）—— 作者实机踩到：开了夜之化身之后，
/// 打黑色牌仍然不加预谋。凡是"非黑色"的判断都只能有这一条出口。
///
/// ⚠️ 副作用：状态/诅咒这类共享池的牌**也算非黑色**。能被"打出"的只有粘液那种少量牌，
/// 且打出它们还要花能量 —— 若将来觉得太慷慨，加一道牌类型过滤即可。
///
/// ## 两条钩子的选择
///   · `BeforeCombatStart`：遗物在这个时机做事是本体惯例（蛇眼/锚），而且**这里不需要玩家选择**
///     （本体的反例：`BeforeCombatStart` 弹不出选择界面，会软锁 —— 见 Improvise/WingIt 的注释）。
///     没有 choiceContext 就传 `ThrowingPlayerChoiceContext`，与主树 `SecretRemedy` 同一手法。
///   · `AfterCardPlayed`：签名里自带 choiceContext，直接透传给 <see cref="Premeditation.GainAsync"/>。
///
/// 两条路都走 <see cref="Premeditation.GainAsync"/> —— 它负责**钳上限**与挂"已揭示"标记，
/// 所以幸运币不会把预谋顶过上限（这一点很关键：它是每回合反复触发的来源）。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class LuckyCoin : ThiefRelic
{
    /// <summary>描述里 <c>{Premeditation}</c> 占位符的名字（与 Scheme 卡同键名，便于对照）。</summary>
    private const string PremeditationKey = "Premeditation";

    /// <summary>起始遗物：不进任何奖励桶，只能由 <see cref="Thief.StartingRelics"/> 显式挂载。</summary>
    public override RelicRarity Rarity => RelicRarity.Starter;

    /// <summary>两条效果的数值都是这个（1 点）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PremeditationKey, 1m)
    ];

    /// <summary>悬停说明走**关键词**「预谋」（它才是完整规则的载体；预谋的 power 是隐藏的，没有图标）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation),

        //描述里提了「非黑色」→ 补上那条关键词悬停（盗贼那批卡都是这么挂的；
        //2026-10-15 作者报「幸运币没有非黑色的 hover」——女神的眷顾同样漏了，一起补）。
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    /// <summary>战斗开始时：闪光 + 1 点预谋。</summary>
    public override async Task BeforeCombatStart()
    {
        Flash();
        await Premeditation.GainAsync(new ThrowingPlayerChoiceContext(), Owner, GainPerTrigger);
    }

    /// <summary>
    /// 每打出一张**非黑色**的牌，获得 1 点预谋（判据见 <see cref="CardUsability.IsNonBlack"/>）。
    ///
    /// ⚠️ **必须挂在 `AfterCardPlayedLate`，不能挂 `AfterCardPlayed`**：
    /// 预谋的"打出攻击牌后整叠清空"是 <see cref="Powers.PremeditationPower"/> 在
    /// **`AfterCardPlayed`** 里做的，而 `Hook.AfterCardPlayed` 是
    /// **先把所有监听者的 `AfterCardPlayed` 跑完、再跑一遍 `AfterCardPlayedLate`**。
    /// 挂在早期那批的话，两者谁先谁后由 `IterateHookListeners` 的遍历顺序决定（不可控）——
    /// 一旦清空排在后面，打出一张非黑色**攻击牌**时这 1 点会被当场清掉，等于白给。
    /// 挂 Late 则顺序确定：**先清空、再 +1**，打完非黑色攻击牌正好剩 1 点。
    ///
    /// （非黑色技能牌本来就不触发清空，挂哪个都一样；差别只在攻击牌，而攻击牌才是这张遗物
    ///   最常触发的场景。）
    /// </summary>
    public override async Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card is not { } card) return;

        //只认自己打出的牌（多人下队友出牌也会广播到这件遗物上）。
        if (card.Owner?.Creature != Owner.Creature) return;

        //黑色 → 不加（唯一判据；开了「夜之化身」后连黑色牌也算非黑色，见 CardUsability.IsNonBlack）。
        if (!CardUsability.IsNonBlack(card, Owner.Creature)) return;

        await Premeditation.GainAsync(choiceContext, Owner, GainPerTrigger);
    }

    /// <summary>每次触发的获得量（从 <see cref="CanonicalVars"/> 读，保证与卡面文案同源）。</summary>
    private int GainPerTrigger => (int)DynamicVars[PremeditationKey].BaseValue;

    /// <summary>
    /// **升级版**：本体遗物「欧洛巴斯之触」（`TouchOfOrobas`）拾起时会把初始遗物替换成"先古版本"，
    /// 内部那张映射表是写死的（燃烧之血→黑血…）；BaseLib 在 `GetUpgradedStarterRelic` 上开了个口子
    /// （`BaseLib.Patches.Content.StarterUpgradePatches`）——**起始遗物只要是 `CustomRelicModel`，
    /// 就改调本方法**。所以接线只有这一行。
    /// </summary>
    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<GoddessFavor>();
}
