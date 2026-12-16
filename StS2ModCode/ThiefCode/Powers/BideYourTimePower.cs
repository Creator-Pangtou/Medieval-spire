using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 伺机待发的载体：**本回合你接下来打出的牌，每张耗能减少 1 点** ——
/// <see cref="PowerModel.Amount"/> = **还剩几张能吃这个减免**（可见，玩家要盯着它）。
///
/// ## 层数口径（2026-10-12 作者重做升级版时定的）
/// **层数 = 剩余张数，不是减免量**：
///  · 普通版给 1 层 → 下一张牌 −1；
///  · 升级版给 2 层 → 下**两**张牌各 −1（作者原话：`升级版改为：你的下两张牌耗能减少 e`）；
///  · **每打出任意一张牌扣 1 层**（`BeforeCardPlayed` → `PowerCmd.Decrement`），扣到 0 自动消失。
/// ⚠️ 所以每层的减免量**恒为 1**，不再随层数变大 —— 与"层数 = 减免量"的旧写法正好相反，
/// 别照旧注释改回去。
///
/// ## 费用修改走钩子而不是"打出时补钱"
/// `TryModifyEnergyCostInCombat` 是引擎**每次问"这张牌现在多少钱"**时都会调的钩子
/// （手牌渲染、可打出性判定、真正扣费），所以减费在**卡面上就看得见**、能量不够时也点得动。
/// 判据照抄本体 `FreeAttackPower`：只认 `PileType.Hand` 与 `PileType.Play`
/// （牌堆/弃牌堆/消耗堆里的牌不改费用），`CostsX` 的牌直接放过（X 费在引擎里是另一条通道）。
///
/// ## 消耗时点：那张牌**开始打出**时就扣一层（照抄本体 `FreeAttackPower`）
/// `BeforeCardPlayed` 里扣层，**不需要"武装"记账**，因为**能量是在 `BeforeCardPlayed` 之前
/// 就扣掉的**（`PlayCardAction` 的顺序是 `SpendResources()` → `OnPlayWrapper()` →
/// `Hook.BeforeCardPlayed` → `OnPlay`）—— 所以"先扣层再结算这张牌"不会让那张牌按原价扣费。
/// 本体的「飞扑」`Pounce`（给下一张技能免费）用的就是这一套。
///
/// 顺带也天然避开了"被自己的来源牌消耗掉"：本 power 是在「伺机待发」的 `OnPlay` 里挂上的，
/// 而同一张牌的 `BeforeCardPlayed` 早已在过去时跑完，那时 power 根本还不存在。
/// （但**再打第二张「伺机待发」时会先扣掉一层**再挂新的 —— 作者设计里就是这么算的：
/// "打出任何一张牌都会消耗这个 power"。）
///
/// ## 回合结束也清掉
/// 设计稿写的是"**本回合**你打出的下一张牌" —— 所以没打牌就拖到回合结束的话，它就该没了。
/// 写法照 <see cref="DisguisePower"/>（本体 `RagePower` 的"本回合有效"模板）：
/// `AfterSideTurnEnd` 里判 `participants.Contains(Owner)` 后 `PowerCmd.Remove(this)`
/// （回合结束钩子对**双方**回合都会广播，不判参与者会把自己在敌人回合结束时也清掉）。
/// </summary>
public sealed class BideYourTimePower : ThiefPower
{
    /// <summary>`{Energy:energyIcons()}` 的宿主 —— 必须叫 "Energy" 且是 `EnergyVar`（见「巧手」的注释）。</summary>
    private const string EnergyKey = "Energy";

    /// <summary>每层减免的能量，恒为 1（见类注释的层数口径）。</summary>
    private const decimal ReductionPerStack = 1m;

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 还剩几张能吃减免。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>只为描述服务：状态栏那句「耗能减少{Energy:energyIcons()}」要能渲染出能量图标。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    public override bool TryModifyEnergyCostInCombat(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;

        if (Amount <= 0) return false;
        if (card.Owner?.Creature != Owner) return false;

        //只改手牌与"正在打出的那张"（照抄本体 FreeAttackPower）。
        if (card.Pile?.Type is not (PileType.Hand or PileType.Play)) return false;

        //X 费牌放过：它的费用在引擎里由另一条通道（CostsX）结算，改这个数没有意义。
        if (card.EnergyCost.CostsX) return false;

        //每层固定减 1（不是 Amount —— Amount 是剩余张数）。
        decimal reduced = originalCost - ReductionPerStack;
        if (reduced < 0m) reduced = 0m;

        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (Amount <= 0) return;
        if (cardPlay?.Card?.Owner?.Creature != Owner) return;

        //只认自己手上/正在打出的牌（与费用钩子的判据保持一致；X 费牌也在内——
        //它照样"打出了下一张牌"，只是减免量对费用没有实际影响）。
        if (cardPlay.Card.Pile?.Type is not (PileType.Hand or PileType.Play)) return;

        Flash();

        //打出一张就少一次（扣到 0 会由引擎自动移除）。
        //⚠️ 是 Decrement 不是 Remove：层数 = 剩余张数，升级版要给**两张**牌各减一次。
        await PowerCmd.Decrement(this);
    }

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        await PowerCmd.Remove(this);
    }
}
