using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 备用工具（Spare Tools）—— 罕见能力：0 费，**立刻把一件随机工具放入手牌**，
/// 并在**接下来的 2（3）个回合开始时**各再放一件。
///
/// ## 随机性按稀有度加权
/// 抽取走 <see cref="ThiefTool.CreateRandomToolInHand"/>（权重表写在
/// <c>ThiefTool.RarityWeights</c>：普通 4 / 罕见 2 / 稀有 1）。设计稿那句
/// 「随机性按照稀有度权重不同」是**括号里的解释**，所以不写进卡面。
///
/// ## 拆分：当场那件在卡里给，后面几件交给 power
/// 卡自己的 `OnPlay` 直接发第一件（玩家立刻看到收益），随后挂 <see cref="SpareToolsPower"/>
/// （层数 = 剩余回合数）负责后面几件 —— 这样"下 N 个回合"的倒数在状态栏看得见，
/// 也不用在卡上自己维护跨回合计数。
/// </summary>
public sealed class SpareTools : ThiefCard
{
    /// <summary>后续还会发牌的回合数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string TurnsKey = "Turns";

    /// <summary>
    /// 卡面两次提到「工具」→ 挂上术语条目的 hover。
    /// ⚠️ 本牌**不是**工具牌（它是职业能力牌），所以没有工具基类那个自动 hover，必须自己挂。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(TurnsKey, 2m)
    ];

    public SpareTools()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //当场那一件。
        await ThiefTool.CreateRandomToolInHand(Owner, combatState);

        //后面几件交给 power 按回合发。
        await PowerCmd.Apply<SpareToolsPower>(
            choiceContext, Owner.Creature, DynamicVars[TurnsKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：后续回合数 2 → 3（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[TurnsKey].UpgradeValueBy(1m);
    }
}
