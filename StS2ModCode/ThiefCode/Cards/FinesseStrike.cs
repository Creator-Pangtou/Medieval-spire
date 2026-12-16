using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 技巧打击（Finesse Strike）—— 普通攻击：1 费，造成 9（11）点伤害，
/// 并在**本回合**获得 2（3）点技巧。
///
/// ## 它与「出神入化」的分工
/// 出神入化是**永久**加技巧的能力牌；这张是"先借一笔、回合末还"的攻击牌 ——
/// 所以它是**铺场牌**：在本回合把外来牌（随机应变/顺手牵羊/一掷千金那一套）打出去之前先垫一笔技巧，
/// 让这一回合的每张外来牌都多打 2（3）点。
///
/// ## 临时技巧走一个**可见的 power**（2026-10-08 用户指定，照本体那三张牌）
/// 用户的参照是战士「预备打击」/ 猎手「预判」/ 故障机器人「集中打击」——那三张给的"本回合 +N 力量/敏捷/集中"
/// 都挂在一个**看得见的** power 上（图标标题就是来源牌的名字），而不是藏起来。
/// 所以这里挂 <see cref="TemporaryFinessePower"/>：它自己把真属性加上、回合结束时连本带利撤掉，
/// buff 栏上会明明白白显示一条「技巧打击 2」。
///
/// ## 它是攻击牌 → 照常吃预谋、照常清空预谋
/// 没有覆写 <see cref="ThiefCard.ClearsPremeditation"/>，所以出这张牌会清空预谋值 ——
/// 打法上是"把攒的预谋打出去（这一下自己吃倍率），再拿临时技巧去铺外面的牌"，
/// 两条养线在同一回合里前后接上。
/// </summary>
public sealed class FinesseStrike : ThiefCard
{
    /// <summary>「打击」标签 —— 吃到「打击木桩」那类「带打击标签的牌」的加成
    /// （本体**所有**名字带 Strike 的牌都挂了它；2026-10-15 作者报我们这几张漏了）。</summary>
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];
    /// <summary>本回合获得的技巧点数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string FinesseKey = "Finesse";

    public FinesseStrike()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move),
        new DynamicVar(FinesseKey, 2m)
    ];

    /// <summary>卡面提到「技巧」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Finesse)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);

        //先打完伤害再加技巧：这一下**吃不到**自己给的技巧（牌面描述也是这个顺序）。
        //
        //⚠️ 加的是**临时技巧（<see cref="TemporaryFinessePower"/>）**，不是直接加 <see cref="FinessePower"/>：
        //   临时那一层会自己把真属性加上、并在回合结束时扣回去（形制照抄本体「预备打击/预判/集中打击」，
        //   见那个 power 的注释）。直接把 BaseValue 加给 FinessePower 会让这种"借的还要还"的语义丢失。
        await PowerCmd.Apply<TemporaryFinessePower>(
            choiceContext, Owner.Creature, DynamicVars[FinesseKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：伤害 9 → 11、技巧 2 → 3（设计稿的 `9（11）` / `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[FinesseKey].UpgradeValueBy(1m);
    }
}
