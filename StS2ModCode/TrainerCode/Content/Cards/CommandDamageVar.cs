using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Powers;

namespace TrainerMod.Content.Cards;

// 仅指令栏的展示副本持有 PreviewActor。不能为预览随机选敌，否则会改变联机随机序列。
internal sealed class CommandDamageVar(decimal amount) : DamageVar(amount, ValueProp.Move)
{
    public override void UpdateCardPreview(CardModel card, CardPreviewMode previewMode, Creature? target, bool runGlobalHooks)
    {
        if (card is not TrainerCommandCard { PreviewActor: { IsAlive: true } beast } ||
            beast.CombatState is not { } combat)
        {
            base.UpdateCardPreview(card, previewMode, target, runGlobalHooks);
            return;
        }
        var enemy = card.TargetType == TargetType.AnyEnemy ? PursuitPower.FixedTarget(card.Owner) : null;
        PreviewValue = Hook.ModifyDamage(card.Owner.RunState, combat, enemy, beast, BaseValue,
            Props, card, null, ModifyDamageHookType.All, previewMode, out _);
    }
}
