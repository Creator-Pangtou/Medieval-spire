using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 越战越勇（Battle Fervor）——普通攻击：1 费。
/// 造成 6 点伤害；这张牌额外造成「当前回合数 × 2（3）」点伤害。
///
/// 伤害用 <see cref="CalculatedDamageVar"/> 现算（照「碾碎」的写法）：
/// 合计 = 6 + 当前回合数 × 倍率。回合数取 <c>PlayerCombatState.TurnNumber</c>
/// （本场战斗的第几回合，从 1 起），所以越拖越疼；升级只抬倍率 2 → 3。
/// 卡面 `{CalculatedDamage:diff()}` 会随回合数实时刷新。
/// 典范模型（图鉴等）返回 0 加成——对不可变模型取 Owner 会抛 CanonicalModelException。
/// </summary>
public sealed class BattleFervor : PaladinCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(6m),
        new ExtraDamageVar(1m),
        new DynamicVar("Multiplier", 2m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(
            (CardModel card, Creature? _) =>
            {
                if (card.IsCanonical) return 0m;
                int turn = card.Owner?.PlayerCombatState?.TurnNumber ?? 0;
                return turn * card.DynamicVars["Multiplier"].BaseValue;
            })
    ];

    public BattleFervor()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.CalculatedDamage, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
        => DynamicVars["Multiplier"].UpgradeValueBy(1m);
}
