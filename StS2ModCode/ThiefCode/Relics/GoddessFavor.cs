using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 女神的眷顾（Goddess's Favor）——**幸运币的升级版**（同为 Starter 稀有度，不进任何奖励桶）。
///
/// 与初始版相比（用户 2026-10-11 定的差异）：
///   · 战斗开始：预谋 1 → **3**；
///   · **新增**：每回合开始时，预谋 1；
///   · 打出非黑色牌后预谋 1、以及最后那句"本局窃取卡池"，与初始版**完全一致**。
///
/// ## 它怎么被拿到（不需要任何遗物接线）
/// 本体遗物「欧洛巴斯之触」（`TouchOfOrobas`）拾起时会把初始遗物替换成它的"先古版本"，
/// 内部是一张**写死的映射表**（燃烧之血→黑血、环蛇之戒→…）。那张表模组改不动，
/// 但 BaseLib 在 `TouchOfOrobas.GetUpgradedStarterRelic` 上开了个口子
/// （`BaseLib.Patches.Content.StarterUpgradePatches`）：**起始遗物只要是 `CustomRelicModel`，
/// 就改调它的 `GetUpgradeReplacement()`**。所以接线只有一处 ——
/// <see cref="LuckyCoin.GetUpgradeReplacement"/> 返回本类。
///
/// ⚠️ 稀有度必须保持 `Starter`（照本体"黑血"`BlackBlood` 的口径）：这样它**不会**出现在
/// 战利品/商店/宝箱里，只能从那条升级路得到。
///
/// 三条效果的实现全部照抄初始版（时序理由见 <see cref="LuckyCoin"/> 的类注释）：
///  · `BeforeCombatStart` 不涉及玩家选择，可以在这里发（传 `ThrowingPlayerChoiceContext`）；
///  · `AfterPlayerTurnStart` 是本体"回合开始"的标准钩子（照「目光长远」`LongViewPower`；
///    本体的顺序是**先抽手牌、再跑这个钩子**，对"回合开始获得资源"没有影响）；
///  · 打出非黑色牌那条**必须挂 `AfterCardPlayedLate`**，否则打非黑色攻击牌时 +1 会被
///    预谋清空当场吃掉（预谋的整叠清空在 `AfterCardPlayed`，Late 保证"先清空、再 +1"）。
///
/// 数值都从 <see cref="CanonicalVars"/> 读，卡面文案与结算同源：
/// `Premeditation` = 战斗开始那一笔（3），`PremeditationPerTrigger` = 两条 1 点触发**共用**的值
/// （想让"每回合"和"每张牌"分别调，把它拆成两个变量即可）。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class GoddessFavor : ThiefRelic
{
    /// <summary>战斗开始时那一笔（设计稿的 3）。</summary>
    private const string PremeditationKey = "Premeditation";

    /// <summary>两条 1 点触发（每回合开始 / 打出非黑色牌后）共用的值。</summary>
    private const string PerTriggerKey = "PremeditationPerTrigger";

    /// <summary>与初始遗物同级：只能被「欧洛巴斯之触」升级得到，不进任何奖励桶（见类注释）。</summary>
    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PremeditationKey, 3m),
        new DynamicVar(PerTriggerKey, 1m)
    ];

    /// <summary>悬停说明走**关键词**「预谋」（完整规则的载体；预谋的 power 是隐藏的，没有图标）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation),

        //描述里提了「非黑色」→ 补上那条关键词悬停（盗贼那批卡都是这么挂的；
        //2026-10-15 作者报「幸运币没有非黑色的 hover」——女神的眷顾同样漏了，一起补）。
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    /// <summary>战斗开始时：闪光 + 预谋 3（初始版是 1）。</summary>
    public override async Task BeforeCombatStart()
    {
        Flash();
        await Premeditation.GainAsync(new ThrowingPlayerChoiceContext(), Owner, GainOnCombatStart);
    }

    /// <summary>
    /// 每回合开始时：预谋 1（**升级版新增的那条**）。
    /// 只认自己的回合开始 —— 这个钩子对每个玩家的回合都会广播（多人下队友的回合不该给我发）。
    /// </summary>
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner) return;

        await Premeditation.GainAsync(choiceContext, Owner, GainPerTrigger);
    }

    /// <summary>
    /// 每打出一张**非黑色**的牌，预谋 1（与初始版完全一致的规则与判据 ——
    /// 开「夜之化身」时连盗贼自己的黑色牌也算非黑色，见 <see cref="CardUsability.IsNonBlack"/>）。
    /// </summary>
    public override async Task AfterCardPlayedLate(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card is not { } card) return;

        //只认自己打出的牌（多人下队友出牌也会广播到这件遗物上）。
        if (card.Owner?.Creature != Owner.Creature) return;

        if (!CardUsability.IsNonBlack(card, Owner.Creature)) return;

        await Premeditation.GainAsync(choiceContext, Owner, GainPerTrigger);
    }

    /// <summary>战斗开始时那一笔（从 <see cref="CanonicalVars"/> 读，保证与卡面文案同源）。</summary>
    private int GainOnCombatStart => (int)DynamicVars[PremeditationKey].BaseValue;

    /// <summary>每次触发的获得量（两条 1 点触发共用）。</summary>
    private int GainPerTrigger => (int)DynamicVars[PerTriggerKey].BaseValue;
}
