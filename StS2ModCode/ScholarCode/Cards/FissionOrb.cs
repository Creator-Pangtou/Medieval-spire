using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 裂变法球（Fission Orb）——0 费稀有攻击，**多人模式专属**。保留。
/// 对随机敌人造成 6（8）点伤害；抽 1 张牌；
/// **守藏：将这张牌的复制加入另一名随机玩家的手牌。**
///
/// · 随机敌人照魔弹术：`TargetingRandomOpponents`，走 `Rng.CombatTargets`，多人一致；
/// · 给队友塞牌照「狂潮 / 共创」：`CardPileCmd.AddGeneratedCardsToCombat([副本], Hand, creator: 我)`
///   → 只在本地那份上弹预览；
/// · 「复制」是**完整复制当前牌面状态**，用 `CreateCloneForPlayer(队友)`（不是从 canonical 新造）：
///   升级等级、费用修正（含本回合/本场减费）、附魔、异变、战斗中加的关键词全部跟着走
///   （字段级复制见 `CardModel.DeepCloneFields`）。唯一不复制的是 SpireField 状态（本卡没有）。
/// </summary>
public sealed class FissionOrb : ScholarCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint
        => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    /// <summary>描述里提到「守藏」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public FissionOrb()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.RandomEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .TargetingRandomOpponents(state)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await CardPileCmd.Draw(choiceContext, 1m, owner);
    }

    /// <summary>守藏：复制一张给另一名随机玩家（不含自己；单人/没有队友时无效果）。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        List<Creature> allies = state.GetTeammatesOf(owner.Creature)
            .Where(c => c is { IsAlive: true, IsPlayer: true } && c.Player != owner)
            .ToList();
        if (allies.Count == 0) return;
        if (owner.RunState.Rng.CombatTargets.NextItem(allies)?.Player is not { } ally) return;

        //完整复制当前牌面状态（升级/费用修正/附魔/异变/战斗中关键词），再把 Owner 换成收牌人；
        //pile 是按 card.Owner 找的，所以必须先转 Owner 再入牌堆。
        //（CreateClone 要求本牌在战斗牌堆里——守藏触发时它在手牌 ✓。）
        CardModel copy = CreateCloneForPlayer(ally);

        IReadOnlyList<CardPileAddResult> results = await CardPileCmd.AddGeneratedCardsToCombat(
            [copy], PileType.Hand, owner);

        if (LocalContext.IsMe(ally)) CardCmd.PreviewCardPileAdd(results);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);
}
