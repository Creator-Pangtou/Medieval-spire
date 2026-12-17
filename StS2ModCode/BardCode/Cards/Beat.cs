using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;

using MedievalSpire.CardEffects;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 鼓点（Beat）——6 费攻击（稀有）。
/// 造成等同于**你所有卡牌耗能总和（升级后两倍）**的伤害。
/// 每当一张**非鼓点牌**耗能变化时，这张牌耗能减少 1。
///
/// 【伤害】
/// 走 <see cref="DamageAdditive"/>（引擎的加法钩子），而不是在 OnPlay 里手动算——
/// 那样卡面数字不会更新（项目约定："卡面显示 = 预览路径调钩子"）。
/// 基础 <see cref="DamageVar"/> 是 0，全部伤害都由这个钩子给出，所以战斗中的伤害预览
/// 显示的就是当前算出来的值，会随费用变化实时刷新。
///
/// 统计手牌、抽牌堆、弃牌堆、消耗堆，以及本次打出的鼓点。
/// 结算区的其他牌不计入。
///
/// 耗能取**真实耗能**（<c>GetAmountToSpend()</c>，含所有修正），不是牌面原始费用——
/// 这样它跟玩家看到的卡面一致：变调/拨弦/舞步/桥段/摇篮曲/强音的改费都会实时反映到伤害上。
///
/// ⚠️ **鼓点自己也算进总和**（设计上明确要求）。代价是减费时会连带掉 1 点伤害，
/// 战斗中的括号显示实时伤害。
///
/// ⚠️ X 费牌**不参与**求和：对 X 费牌 <c>GetAmountToSpend()</c> 返回的是**你当前的能量**，
/// 加进来等于把能量本身又喂成伤害，不是"耗能总和"的本意。
///
/// 【减费】
/// 监听由 <see cref="Patches.BeatCostChangePatch"/> 统一广播——见那个类的注释：
/// 引擎的 <c>EnergyCostChanged</c> 事件几乎不发（改费方法只写数据），所以补丁同时挂在
/// 五个改费入口与 <c>InvokeEnergyCostChanged</c> 上。（让鼓点自己订阅全场每一张牌的事件
/// 也太脆：牌会进出牌堆，新牌还会被不断造出来。）
/// 减费是本场战斗累积的（<c>AddThisCombat</c>），回合结束不清，与"保留"式的用法一致。
///
/// ⚠️ 触发条件**必须**是"非鼓点牌"：若写成"其他牌"，两张鼓点会互相减费直到把彼此压成 0 费，
/// 而且因为减费会连带降低伤害，这个循环还会一直持续下去。守卫在 BeatNotifier.Notify 开头。
/// </summary>
public sealed class Beat : BardCard
{
    /// <summary>每有一次非鼓点牌的费用变化，自己减多少费。</summary>
    private const int CostDropPerChange = 1;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        //基础伤害交给钩子算，这里写 0——卡面的伤害预览 就是钩子给出的值。
        new DamageVar(0m, ValueProp.Move)
    ];

    public Beat()
        : base(6, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override decimal DamageAdditive(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this) return 0m;
        //⚠️ 必须限定"正经的攻击伤害"：附魔「腐化」（Corrupted）打出时会自伤 2 点，而且
        //**把那 2 点伤害的 cardSource 也记成这张牌**（`CreatureCmd.Damage(…, 2m,
        // Unblockable|Unpowered|Move, base.Card)`）。只按 cardSource 认亲的话，自伤会被加上
        // 整个耗能总和 → 打出即自杀（玩家 2026-10-07 报过）。
        //IsPoweredAttack = Move && !Unpowered：本卡的攻击是 Move（预览路径同样是 Move），
        //腐化的自伤带 Unpowered → 正好挡掉。
        if (!props.IsPoweredAttack()) return 0m;
        if (Owner is not { } owner) return 0m;
        if (dealer != owner.Creature) return 0m;
        if (CombatState is null) return 0m;

        decimal sum = TotalCostOfAllCards(owner, cardPlay);
        return IsUpgraded ? sum * 2m : sum;
    }

    private decimal TotalCostOfAllCards(Player owner, CardPlay? cardPlay)
    {
        // 单独计算自身，避免从手牌进入结算区后漏算，或在重放时重复计算。
        // EnergyValue 保留出牌时的费用，包括自动打出时未实际支付的部分。
        decimal total = EnergyCost.CostsX ? 0m
            : cardPlay?.Card == this ? PlayedCost(cardPlay)
            : EnergyCost.GetAmountToSpend();

        foreach (CardModel card in CardPile.GetCards(
                     owner, PileType.Hand, PileType.Draw, PileType.Discard, PileType.Exhaust))
        {
            if (card == this || card.EnergyCost.CostsX) continue;   //X 费牌没有固定耗能可加（见类注释）

            total += card.EnergyCost.GetAmountToSpend();
        }

        return total;
    }

    /// <summary>
    /// 由 <see cref="Patches.BeatCostChangePatch"/> 回调：某张**非鼓点牌**的费用变了。
    ///
    /// 只负责减自己的费——总和不必在这里维护，因为伤害是每次现算的。
    /// </summary>
    internal void OnOtherCardCostChanged()
    {
        if (CombatState is null) return;

        EnergyCost.AddThisCombat(-CostDropPerChange);

        //AddThisCombat 只写数据、不发事件，卡面数字得手动刷（与桥段/强音同一套做法）。
        NCard.FindOnTable(this)?.PlayRandomizeCostAnim();
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .Volley(Motif.Beat, TotalCostOfAllCards(Owner, cardPlay) * (IsUpgraded ? 2 : 1))
            .Execute(choiceContext);
    }

    /// <summary>升级：伤害从"总和"变成"总和的两倍"（设计稿里括号中的"两倍"）。</summary>
    protected override void OnUpgrade()
    {
    }
}
