using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 神圣新星（Holy Nova）——罕见攻击：2 费，对所有敌人造成 10（13）点伤害，
/// 然后**随机触发一个光环堆中的光环效果**（按光环规则实时结算，不算出牌）。
///
/// 随机选择走 <c>RunState.Rng.CombatCardGeneration</c>（与增援光环同一条流，多人一致）。
/// 触发只调用光环自身的 TriggerAura / GenericAura.Trigger，不会移动/替换光环牌。
///
/// **随机池排除自己与正在触发中的光环**：「神授之术」可以把这张牌本身变成光环，
/// 不排除自己会形成"触发 → 选中自己 → 再触发"的无限递归（战斗卡死、无异常日志）。
/// 见 <see cref="AuraTriggerGuard"/>。
/// </summary>
public sealed class HolyNova : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move)
    ];

    public HolyNova()
        : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingAllOpponents(combatState)
            .Volley(Motif.Nova)
            .Execute(choiceContext);

        // 排除自己与正在触发中的牌。
        // 「神授之术」把神圣新星也变成光环后，原效果会随机触发光环堆里的一张——
        // 不排除自己就会「触发 → 选中自己 → 再触发」无限递归（异步环永远不返回，
        // 表现为战斗卡死、日志停在触发那一刻）；排除正在触发中的牌则防住
        // 神圣新星 ↔ 审判光环这类互相选中的环。
        CardPile pile = AuraPile.Aura.GetPile(Owner);
        List<CardModel> candidates = pile.Cards
            .Where(card => card != this
                && card.Pile?.Type == AuraPile.Aura
                && !AuraTriggerGuard.IsActive(card))
            .ToList();
        if (candidates.Count == 0) return;

        Rng rng = Owner.RunState.Rng.CombatCardGeneration;
        CardModel chosen = candidates[rng.NextInt(candidates.Count)];

        if (chosen is PaladinAuraCard aura)
        {
            CombatFlourish.AuraFlash(Owner.Creature, chosen);
            await aura.TriggerAuraAndNotify(choiceContext);
        }
        else if (GenericAura.StateFor(chosen) != null)
        {
            CombatFlourish.AuraFlash(Owner.Creature, chosen);
            await GenericAura.Trigger(choiceContext, chosen);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
