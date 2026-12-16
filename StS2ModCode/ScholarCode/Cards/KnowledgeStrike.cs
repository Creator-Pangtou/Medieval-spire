using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 知识打击（Knowledge Strike）——普通攻击：1 费，造成 6（9）点伤害，
/// **失去 1 层枯竭，本回合获得 1 点智慧**（照本体「预谋打击」的临时属性写法：真智慧 + 临时借条）。
/// 智慧固定 1 点，不随升级变化；升级只加伤害。（2026-12-05 作者改版：伤害 8（11）→ 6（9），
/// 增加「失去 1 层枯竭」。）
/// </summary>
public sealed class KnowledgeStrike : ScholarCard
{
    /// <summary>名字带「打击/Strike」→ 挂本体 CardTag.Strike（完美打击、地狱狂徒等按 Strikes 计数）。</summary>
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new PowerVar<TemporaryWisdomPower>("Wisdom", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion),
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)
        ]);

    public KnowledgeStrike()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner is not { } owner) return;

        // 失去 1 层枯竭（设计稿语序：伤害 → 枯竭 → 智慧）。
        if (owner.Creature.GetPower<DepletionPower>() is { Amount: > 0 } depletion)
        {
            decimal loss = Math.Min(1m, depletion.Amount);
            if (loss > 0m)
            {
                await PowerCmd.Apply<DepletionPower>(
                    choiceContext, owner.Creature, -loss, owner.Creature, this);
            }
        }

        await PowerCmd.Apply<TemporaryWisdomPower>(
            choiceContext, owner.Creature, DynamicVars["Wisdom"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(3m);
}
