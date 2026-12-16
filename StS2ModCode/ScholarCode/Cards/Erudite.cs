using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Patches.Hooks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 博学（Erudite）——稀有攻击：0 费。
/// **只有当你的手牌达到上限时才能打出。** 对所有敌人造成 30（40）点伤害。
///
/// 限制与高亮照本体「华丽收场」（GrandFinale）：
///   · <see cref="IsPlayable"/> 读当前手牌数 vs
///     `MaxHandSizePatch.GetMaxHandSize(player, CardPile.MaxCardsInHand)`（含满腹经纶加成）；
///     直接读 `CardPile.MaxCardsInHand` 会漏掉 `IMaxHandSizeModifier`；
///   · <see cref="ShouldGlowGoldInternal"/> 跟 `IsPlayable` 走，条件满足时卡面发金光。
/// </summary>
public sealed class Erudite : ScholarCard
{
    protected override bool ShouldGlowGoldInternal => IsPlayable;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(30m, ValueProp.Move)
    ];

    protected override bool IsPlayable
    {
        get
        {
            if (!base.IsPlayable) return false;
            if (Owner is not { } owner) return false;

            int maxHand = MaxHandSizePatch.GetMaxHandSize(owner, CardPile.MaxCardsInHand);
            return PileType.Hand.GetPile(owner).Cards.Count >= maxHand;
        }
    }

    public Erudite()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(10m);
}
