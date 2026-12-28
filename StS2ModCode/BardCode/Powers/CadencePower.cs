using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 韵律（Cadence）：效果对标原版活力（VigorPower），但作用于**格挡**而非攻击伤害。
/// 「你的下一张能获得格挡的牌，其获得的格挡增加 Amount 点」，该牌结算完毕后**整叠消耗**。
///
/// 格挡判定与原版拉伸一致，牌面或附魔提供格挡都算。
///
/// 与原版活力的逐一对应（VigorPower.cs 的 BeforeAttack / ModifyDamageAdditive / AfterAttack）：
///   活力：BeforeAttack 武装 + 记录起始层数 → ModifyDamageAdditive 加成 → AfterAttack 整叠扣除
///   韵律：BeforeCardPlayed 武装 + 记录起始层数 → ModifyBlockAdditive 加成 → AfterCardPlayed 整叠扣除
///
/// ⚠️ 消耗时扣的是「武装这张牌时的层数」，**不是固定的 1 层**——这是原版活力的做法：
/// 牌结算过程中新获得的韵律不该被这张牌一起吃掉。
/// 曾经写成 PowerCmd.Decrement（扣 1 层），导致 2 层韵律打完一张防御只掉 1 层、
/// 还能继续给下一张牌加成。
///
/// 另：格挡没有 AfterAttack 那样的收尾钩子，消耗点只能放在 AfterCardPlayed；
/// 也不能提到 BeforeCardPlayed 去消耗（原版 FreeSkillPower 是那个时机），
/// 格挡要到牌的 OnPlay 里才产生，提前消耗会导致加成为 0。
/// </summary>
public sealed class CadencePower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>正在吃这次加成的牌（只认这一张）。</summary>
    private CardModel? _armedCard;

    /// <summary>武装这张牌时的层数——消耗时按它扣，牌中途新加的层数不受影响。</summary>
    private int _amountWhenCardStarted;

    /// <summary>
    /// 这张牌结算期间**真的**吃到过加成没有（见 AfterCardPlayed 的说明）。
    /// </summary>
    private bool _appliedToArmedCard;

    // 0.111 的 EnchantmentModel 尚无 GainsBlock，旧版直接识别伶俐。
    private static readonly System.Func<EnchantmentModel, bool>? EnchantmentGainsBlock =
        typeof(EnchantmentModel).GetProperty("GainsBlock")?.GetMethod?
            .CreateDelegate<System.Func<EnchantmentModel, bool>>();

    private static bool GainsBlock(CardModel card) =>
        card.GainsBlock || (card.Enchantment is { } enchantment &&
            (EnchantmentGainsBlock?.Invoke(enchantment) ?? enchantment is Adroit));

    /// <summary>能获得格挡的牌打出前武装自己，并记录起始层数。</summary>
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay?.Card is not { } card) return Task.CompletedTask;
        if (card.Owner?.Creature != Owner) return Task.CompletedTask;
        if (!GainsBlock(card)) return Task.CompletedTask;
        if (_armedCard is not null) return Task.CompletedTask;

        _armedCard = card;
        _amountWhenCardStarted = Amount;
        _appliedToArmedCard = false;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 我获得格挡时的加法加成。返回「要增加的量」，不改则返回 0m。
    ///
    /// 分两种调用时机，判据不同：
    ///
    /// **① 预览（`cardPlay == null`）——就是卡面显示的计算。**
    /// `BlockVar.UpdateCardPreview` 的调用是
    /// `Hook.ModifyBlock(state, card.Owner.Creature, base.BaseValue, Props, card, null, ...)`，
    /// 即 `cardSource` = 那张牌、`cardPlay` = null。
    /// 这里**必须把加成算进去**，否则牌面永远显示基础值（玩家反馈的显示 bug）。
    /// 与活力同款处理——活力也会让手牌里**每一张**攻击牌都显示 +X（它们都是"下一张"的候选）。
    ///
    /// **② 实际打出**——只认被 `BeforeCardPlayed` 武装的那一张，避免同一次结算里
    /// 无关的格挡来源也吃到加成。伶俐沿用本次出牌的 CardPlay。
    /// </summary>
    public override decimal ModifyBlockAdditive(Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner || !props.IsPoweredCardOrMonsterMoveBlock()) return 0m;

        //① 预览：按"这张牌能不能获得格挡"判定（与武装阶段的判据一致）。
        if (cardPlay is null)
        {
            return cardSource is { } card && card.Owner?.Creature == Owner && GainsBlock(card)
                ? Amount
                : 0m;
        }

        //② 实际打出：只认被武装的那一张。
        if (_armedCard is null || cardPlay.Card != _armedCard) return 0m;

        //记下"这张牌真的吃到加成了"——AfterCardPlayed 按它决定要不要消耗。
        _appliedToArmedCard = true;
        return _amountWhenCardStarted;
    }

    /// <summary>
    /// 回合结束时清掉武装状态。
    ///
    /// ⚠️ **不清会出大问题**：`_armedCard` 只在"那张牌打完"时才被清（见 AfterCardPlayed），
    /// 而被武装的牌完全可能这一回合根本没打出去——最典型的是回合结束被弃掉。
    /// 那时 `_armedCard` 就一直挂着，而 BeforeCardPlayed 里有 `if (_armedCard is not null) return;`
    /// 这道闸，于是**接下来所有能获得格挡的牌都武装不上**，加成整体失效——
    /// 玩家看到的就是"韵律突然不好使了"，且很难复现（要恰好有一张格挡牌没打出去）。
    ///
    /// 用 BeforeSideTurnEnd + participants 判定，与本体 ChainsOfBindingPower 的写法一致
    /// （两版 sts2.dll 里都有这个钩子）。
    /// </summary>
    public override Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return Task.CompletedTask;

        _armedCard = null;
        _amountWhenCardStarted = 0;
        _appliedToArmedCard = false;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 结算完毕后整叠消耗——但**只有真的加成过才消耗**。
    ///
    /// 判据是 <c>_appliedToArmedCard</c>（由上面的 ModifyBlockAdditive 记），
    /// 而不是"武装过就消耗"。因为"能获得格挡"（<c>GainsBlock</c>）只说明这张牌**可以**产生格挡，
    /// 不保证它**真的**会产生：前奏就是典型——它的格挡整段挂在落幕里，
    /// 能量没正好花光时打出前奏一点格挡都没有。若在这里照扣，
    /// 玩家会平白丢掉整叠韵律（而且那张牌什么都没做）。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card is null || cardPlay.Card != _armedCard) return;

        int consumed = _amountWhenCardStarted;
        bool applied = _appliedToArmedCard;

        _armedCard = null;
        _amountWhenCardStarted = 0;
        _appliedToArmedCard = false;

        if (!applied || consumed <= 0) return;

        //「不绝」在场时不消耗——加成照给，整叠韵律留在身上。
        //（活力那一侧改不动本体源码，由 Patches/VigorNoConsumeWhileUnceasingPatch 挂 Harmony 拦。
        //  同频/共振那种"手写移除"的消耗点也各查各的，判据统一在 UnceasingPower.ProtectsConsumption。）
        if (UnceasingPower.ProtectsConsumption(Owner)) return;

        Flash();
        await PowerCmd.ModifyAmount(choiceContext, this, -consumed, null, null);
    }
}
