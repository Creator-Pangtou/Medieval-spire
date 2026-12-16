using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Cards;

using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 技巧（Finesse）：**增加非黑色牌造成的伤害以及获得的格挡**，数值等同于层数（加算，不是倍率）。
///
/// ## 与「预谋」的分工（刻意错开，别合并）
///  · <see cref="PremeditationPower"/> —— 挂**盗贼自己的攻击**，**乘法** `×(1+0.25×N)`；
///  · 本 power —— 挂**非黑色牌**（非盗贼卡池的牌，含无色），**加算** `+N`，**伤害与格挡都吃**。
/// 于是盗贼有两条独立的养线：预谋强化本职输出，技巧反过来强化"从别人那儿弄来的牌"
/// （随机应变/顺手牵羊/一掷千金那套）。
///
/// ## 两条钩子的判据
/// 伤害侧（<c>ModifyDamageAdditive</c>）：`dealer == Owner` + `props.IsPoweredAttack()` + 牌非黑；
/// 格挡侧（<c>ModifyBlockAdditive</c>）：`target == Owner` + `props.IsCardOrMonsterMove()` + 牌非黑。
/// 两侧的 props 判据分别照抄本体 `TaintedPower` 与 `UnmovablePower`/`FrailPower` 的写法。
///
/// ⚠️ **加算钩子挂单实例 power 上**，不存在"牌堆里 N 张同名牌 = 2^N"的乘算陷阱
/// （那个陷阱只属于挂在卡牌模型上的**乘法**钩子）。但整场广播的门还是要早退：
/// `Amount &lt;= 0` 与"不是自己"的判据都写在最前面。
///
/// ⚠️ **两个版本的伤害钩子签名不同**（0.111 多第 6 参 `CardPlay?`），格挡钩子两版本相同 ——
/// 所以只有伤害那一处需要 `#if BETA`。
/// </summary>
public sealed class FinessePower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 加多少（可见，玩家要盯着它）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    // ⚠️ 伤害钩子的版本签名差异，只在签名处分叉、共用同一个逻辑体（与 WeakpointPower 同一写法）。
#if BETA
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => DamageBonusFor(dealer, props, cardSource);
#else
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => DamageBonusFor(dealer, props, cardSource);
#endif

    // 格挡钩子两版本签名相同，不需要分叉（已对照 refs 双快照核实）。
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
        => BlockBonusFor(target, props, cardSource);

    /// <summary>非黑色牌打出的攻击伤害 +Amount。</summary>
    private decimal DamageBonusFor(Creature? dealer, ValueProp props, CardModel? cardSource)
    {
        if (Amount <= 0) return 0m;
        if (dealer != Owner) return 0m;
        if (!props.IsPoweredAttack()) return 0m;

        return IsNonBlackCardOfMine(cardSource) ? Amount : 0m;
    }

    /// <summary>非黑色牌获得的格挡 +Amount。</summary>
    private decimal BlockBonusFor(Creature target, ValueProp props, CardModel? cardSource)
    {
        if (Amount <= 0) return 0m;
        if (target != Owner) return 0m;
        if (!props.IsCardOrMonsterMove()) return 0m;

        return IsNonBlackCardOfMine(cardSource) ? Amount : 0m;
    }

    /// <summary>
    /// "非黑色且是自己打出的牌"：非盗贼卡池 = 不是 <see cref="ThiefCard"/>（盗贼池里的牌都继承它）。
    /// 同时要求牌的拥有者是本 power 的持有者 —— 免得队友/敌人的外来牌也吃加成。
    ///
    /// 抽成 **public static**：'技巧'的词面判据（"非黑色牌"）在本模组里**只写这一处**，
    /// 「变装」那类监听出牌的 power 直接用同一个方法，免得两处口径走散。
    /// </summary>
    public static bool IsMyNonBlackCard(CardModel? cardSource, Creature owner)
        => cardSource is not null
           && cardSource.Owner?.Creature == owner
           //⚠️ 判据本体已收进 `CardUsability.IsNonBlack`（它认得先古牌「夜之化身」的
           //   "所有牌都视为非黑色"）—— 这里只补"是不是自己打出的"这一条，别再写 `is not ThiefCard`。
           && CardUsability.IsNonBlack(cardSource, owner);

    private bool IsNonBlackCardOfMine(CardModel? cardSource) => IsMyNonBlackCard(cardSource, Owner);
}
