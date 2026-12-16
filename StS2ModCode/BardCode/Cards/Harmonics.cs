using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 共振（Harmonics）——1 费攻击（罕见）。
/// 对所有敌人造成 4（6）点伤害 2 次。**敏捷和韵律也会作用于这张牌**。
///
/// 「作用于这张牌」的含义：敏捷与韵律的层数当作**伤害加成**直接加进去
/// （敏捷本来只加格挡，这张牌把它挪用到了伤害上），且**每一段都加**——
/// 与活力对多段攻击、敏捷对多次格挡的行为一致。
///
/// 打出后**消耗掉韵律**。注意这张牌不吃 CadencePower 自身的
/// 「武装 → 加成 → 消耗」流程（它 GainsBlock 为 false，韵律不会被武装），
/// 所以这里手动读取层数并在结算后移除整个韵律。
///
/// 也正因为是**手写移除**，「不绝」（<see cref="UnceasingPower"/>）那道写在
/// <c>CadencePower.AfterCardPlayed</c> 里的判断管不到这里——得自己查一次
/// （<see cref="UnceasingPower.ProtectsConsumption"/>）。
/// </summary>
public sealed class Harmonics : BardCard
{
    /// <summary>攻击段数（固定 2 段，不随升级变化）。</summary>
    private const int Hits = 2;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<DexterityPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public Harmonics()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    /// <summary>
    /// 「敏捷和韵律也会作用于这张牌」的落点——把两者的层数当作**伤害加法加成**返回。
    ///
    /// 走钩子而不是在 OnPlay 里手动加，是因为**卡面显示也走这条链**：
    /// `DamageVar.UpdateCardPreview` 的计算是
    /// `Hook.ModifyDamage(runState, combatState, target, card.Owner.Creature, base.BaseValue, Props, card, ...)`，
    /// 带上 `cardSource = 这张卡`。所以在钩子里加成，**卡面数字会自动跟着变**——
    /// 手动在 OnPlay 里算则只有实际伤害对、牌面永远显示基础值。
    ///
    /// 多段攻击：`ModifyDamageAdditive` 每段都会被调用一次，所以**每一段都加**
    /// （与活力对多段攻击、敏捷对多次格挡的行为一致）。
    ///
    /// 只认 `cardSource == this`，不会影响自己打出的别的伤害来源。
    /// </summary>
#if BETA
    /// <summary>beta（0.111）：伤害钩子多了第 6 参 <c>CardPlay?</c>，签名照改（本体不需要它）。</summary>
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
#else
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
#endif
    {
        if (cardSource != this) return 0m;
        //只认"正经的攻击伤害"：附魔「腐化」的自伤也带着这张牌当 cardSource（且带 Unpowered），
        //不加这道闸的话自伤会连带吃满敏捷+韵律。详见 Beat.cs 里的同款说明。
        if (!props.IsPoweredAttack()) return 0m;
        if (Owner is not { } owner) return 0m;
        if (dealer != owner.Creature) return 0m;

        int dexterity = owner.Creature.GetPower<DexterityPower>()?.Amount ?? 0;
        int cadence = owner.Creature.GetPower<CadencePower>()?.Amount ?? 0;

        return dexterity + cadence;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        //只传基础值——敏捷与韵律的加成由上面的 ModifyDamageAdditive 统一给出
        //（写在钩子里，卡面显示和实际结算才会一致；这里再手动加一次会双重计入）。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay).WithHitCount(Hits).TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //消耗韵律（设计稿明确要求：这张牌会消耗韵律）。
        //必须在伤害结算**之后**移除——上面那个钩子要在结算期间读到层数。
        //
        //⚠️「不绝」在场时**不消耗**（加成照给、整叠韵律留在身上）。
        //这张牌 GainsBlock 为 false，韵律压根不会被武装，所以走不到 CadencePower 那道判断，
        //是**手写移除**——得像同频那样自己查一次。
        if (UnceasingPower.ProtectsConsumption(Owner.Creature)) return;

        if (Owner.Creature.GetPower<CadencePower>() is { Amount: > 0 } cadencePower)
        {
            await PowerCmd.Remove(cadencePower);
        }
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
