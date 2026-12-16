using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 窃取（Pickpocket）——普通攻击：造成 6（8）点伤害，获得 4（5）层**赃物**。**消耗**。
///
/// 盗贼的"顺手拿一笔"：伤害不高，但把赃物堆起来 —— 赃物战斗结束会变成金币奖励
/// （见 <see cref="LootPower"/>）。带消耗，所以是"一次性兑现"而不是可持续来源。
///
/// 它是攻击牌：照常吃预谋的伤害倍率、打出后照常清空预谋（没覆写 `ClearsPremeditation`）。
/// 赃物加在**自己**身上（不是被打的目标）—— 它是玩家的战利品计数。
/// </summary>
public sealed class Pickpocket : ThiefCard
{
    /// <summary>描述里 <c>{Loot}</c> 占位符的名字。</summary>
    private const string LootKey = "Loot";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Pickpocket()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new DynamicVar(LootKey, 4m)
    ];

    /// <summary>赃物是 power 不是关键词，卡面 hover 自己挂（与剽窃同款）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LootPower>()
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);

        //silent: true —— 赃物是常驻计数器，别播"获得状态"的提示音/特效。
        await PowerCmd.Apply<LootPower>(
            choiceContext, Owner.Creature, DynamicVars[LootKey].BaseValue, Owner.Creature, null, silent: true);
    }

    /// <summary>升级：伤害 6 → 8、赃物 4 → 5（设计稿的 `6（8）` / `4（5）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[LootKey].UpgradeValueBy(1m);
    }
}
