using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 扬沙（Sand Toss）—— 普通技能：获得 **5 点格挡**，并给予所有敌人 **2（3）层虚弱和弱点**。消耗。
///
/// 盗贼唯一的"群体减益"：虚弱（本体 <see cref="WeakPower"/>）削敌人的攻击，
/// 弱点（自家的 <see cref="WeakpointPower"/>）让自己接下来的攻击更疼 ——
/// 正好给"攒预谋然后一击倾泻"的那一发铺路（弱点加成在伤害结算里是加算，与预谋的乘算叠乘）。
///
/// ## 两个减益共用一个数值
/// 设计稿写的是"2（3）层虚弱**和**弱点"，所以只放**一个** `DynamicVar` 给两处 `PowerCmd.Apply` 用，
/// 卡面也只渲染一次 —— 这样升级时两者永远同步，不会出现"改了虚弱忘了弱点"。
///
/// ⚠️ 格挡固定 5，但 loc 仍要写 `{Block:diff()}` —— `:diff()` **不是**"升级会变"的标记，
///    而是"显示**预览值**（附魔灵巧 / 坚定不移等钩子修正后的值）并按升级差着色"的格式化器；
///    固定值在没有修正时不会标绿。裸 `{Block}` 只显示 BaseValue —— 灵巧/坚定不移改了实际格挡、
///    卡面却不变（2026-10-22 玩家报）。
/// </summary>
public sealed class SandToss : ThiefCard
{
    /// <summary>两个减益共享的层数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string DebuffKey = "Debuff";

    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move),
        new DynamicVar(DebuffKey, 2m)
    ];

    /// <summary>两个减益的悬停：虚弱是本体 power，弱点是自家的（都不做关键词，得自己挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    public SandToss()
        : base(2, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.CombatState is not { } combatState) return;

        //先 ToList 快照：在遍历过程中可能有敌人死掉/战斗结束，别抱着实时视图改集合
        //（照抄吟游 `AeolianPower` 的写法）。
        List<Creature> enemies = [.. combatState.HittableEnemies];
        if (enemies.Count == 0) return;

        decimal stacks = DynamicVars[DebuffKey].BaseValue;

        //复数版 `PowerCmd.Apply` 一次打给所有敌人（每张牌只播一次音效/特效）。
        await PowerCmd.Apply<WeakPower>(choiceContext, enemies, stacks, Owner.Creature, this);
        await PowerCmd.Apply<WeakpointPower>(choiceContext, enemies, stacks, Owner.Creature, this);
    }

    /// <summary>升级：减益 2 → 3 层（设计稿的 `2（3）`）。格挡固定 5 不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[DebuffKey].UpgradeValueBy(1m);
    }
}
