using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Vfx;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 完美谢幕（Curtain Call）——4 费攻击（稀有）。
/// 这张牌的能耗固定为 4。落幕：对所有敌人造成 66（88）点伤害。
///
/// 「能耗固定」= 免疫一切增减费效果。**这是刻意的**：它带落幕，
/// 若能靠减费把费用压到 0，落幕的条件（剩余能量恰好等于费用）就形同虚设。
/// </summary>
public sealed class CurtainCall : BardCard
{
    /// <summary>费用恒定值——与构造参数里的 4 保持一致。</summary>
    private const int FixedCost = 4;

    /// <summary>落幕。描述里手写金色关键词（游戏不会自动追加）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(66m, ValueProp.Move),
        //只为描述服务：卡面里的 {Energy:energyIcons()} 需要一个名为 Energy 的 EnergyVar
        //才能渲染出能量图标（照原版「女妖之嚎」的写法）。值就是这张牌的固定费用 4。
        new EnergyVar(FixedCost)
    ];

    public CurtainCall()
        : base(FixedCost, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    /// <summary>
    /// 声明费用恒定，供别的牌（舞步这类改费效果）查询后跳过自己。
    /// 光靠下面的 Late 钩子只能"把自己的值钉回去"，挡不住对方已经付出的代价——
    /// 舞步换费时会把自己也改成 4 费，而本牌纹丝不动，变成纯亏。
    /// </summary>
    public override bool HasFixedCost => true;

    /// <summary>
    /// 费用恒定，免疫一切增减费效果（含玩家自己的 power / 遗物 / 别的牌给的本场战斗修饰符）。
    ///
    /// 本体**没有**任何费用锁定机制（穷举确认过），可行的做法是借用钩子顺序：
    /// `CardModel` 自己就是 combat hook listener（战斗堆里的每张牌都会进监听列表），
    /// 且列表产出顺序是「power → relic → potion → orb → **卡牌**」，
    /// 而 Late 那一趟又在所有 Early 之后——所以本牌的 Late 必然压过自己玩家侧的一切修改器。
    ///
    /// 取值用 `GetWithModifiers(CostModifiers.None)`（= `_base`，吃升级但不吃任何修饰符），
    /// **不能用 `Canonical`**——那是"印在纸上的费用"，不反映升级。
    /// 该调用不会再触发钩子，无递归风险。
    ///
    /// 局限：排在"我的卡"之后的**其它生物**的 Late 仍能覆盖（本体没有这种模型，
    /// 但别的模组可能有）。本模组不涉及多人 PvP 改费，暂不处理。
    /// </summary>
    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;

        if (card != this) return false;

        int fixedCost = EnergyCost.GetWithModifiers(CostModifiers.None);
        if (originalCost == fixedCost) return false;

        modifiedCost = fixedCost;
        return true;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is null || !IsFinale(cardPlay)) return;

        int ticks = MelodyTicks;
        await Strike(choiceContext, cardPlay, ticks);
        await BroadcastMelody(choiceContext, BardKeywords.Finale, ticks);
    }

    /// <summary>滑弦强制触发：落幕 = 对所有敌人再造成一次伤害。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;
        if (play is { } cardPlay) await Strike(choiceContext, cardPlay, 1);
    }

    private async Task Strike(PlayerChoiceContext choiceContext, CardPlay cardPlay, int hits)
    {
        if (CombatState is not { } combatState) return;

        int hit = 0;
        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount(hits)
            .TargetingAllOpponents(combatState)
            .WithAttackerAnim("Attack", 0f)
            .BeforeDamage(() => CurtainCallVfx.Play(combatState.HittableEnemies, hit++ > 0))
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：66 → 88。
        DynamicVars.Damage.UpgradeValueBy(22m);
    }
}
