using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 禁忌之书（Forbidden Book）——**先古能力**：1 费，**升级后获得保留**（守藏靠保留触发）。
/// **失去 2 点最大生命值。战斗结束后，额外掉落 1 个遗物。**
/// **守藏：获得 1 点力量，将这张牌变化为古老法典（升级版变出古老法典+）。**
///
/// 与 <see cref="ElderCodex"/> 同源（尘封魔典随机给出的两张先古卡，给的时候已经升级），
/// 两张牌通过守藏在本场战斗内互相变化。
///
/// · 最大生命值损失走 <see cref="EngineCompat.LoseMaxHpAsync"/>：0.111 与 0.113/0.114
///   的 `CreatureCmd.LoseMaxHp` 第 4 参不同（bool isFromCard / CardModel? cardSource），
///   主树按 0.111 编译、同一份 dll 要跑 0.114，所以必须运行时选重载；
/// · 战斗结束的额外遗物：<see cref="ForbiddenBookPower.AfterCombatEnd"/> →
///   `room.AddExtraReward(player, new RelicReward(player))`（照本体「禁忌魔典」/「黑星」）。
/// </summary>
public sealed class ForbiddenBook : ScholarCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Hoard];

    /// <summary>升级获得「保留」（2026-11-30 作者口径：两张先古书牌都是升级后才加保留）。</summary>
    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard),
            HoverTipFactory.FromPower<StrengthPower>(),
            HoverTipFactory.FromCard<ElderCodex>(IsUpgraded)
        ]);

    public ForbiddenBook()
        : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await EngineCompat.LoseMaxHpAsync(choiceContext, owner.Creature, 2m, this);
        await PowerCmd.Apply<ForbiddenBookPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    /// <summary>守藏：获得 1 点力量，然后变化为古老法典（升级版 → 升级版）。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await PowerCmd.Apply<StrengthPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);

        CardModel replacement = state.CreateCard(ModelDb.Card<ElderCodex>(), owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(replacement);
        }

        await CardCmd.Transform(this, replacement);
    }
}
