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

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 古老法典（Elder Codex）——**先古能力**：1 费，**升级后获得保留**（守藏靠保留触发）。
/// **战斗结束后，随机升级你牌组中的 2 张牌。**
/// **守藏：获得 1 点敏捷，将这张牌变化为禁忌之书（升级版变出禁忌之书+）。**
///
/// 由先古之民「达弗」的先古遗物**尘封魔典**（DustyTome）给出：那件遗物动态扫角色卡池里
/// **Ancient 稀有度**的卡、随机挑一张并**升级**后加入牌组，所以这两张先古卡不需要额外接入。
///
/// · 战斗结束的结算：<see cref="ElderCodexPower.AfterCombatEnd"/>（power 尚未被清除的最后一个窗口；
///   取牌/随机/升级照本体先古遗物**「战锤」WarHammer** 的写法，`CardCmd.Upgrade`。
///   **不要挂 `AfterCombatVictory`**——那时 power 已被移除，见 power 类注释）；
/// · 守藏变形：照「研习笔记/变形卷轴」的 `CardCmd.Transform` 口径——**只换手牌里的这张战斗克隆**
///   （本场战斗内两形态互相变化；牌组里的原牌不变）。升级版变出升级版（小括号 = 升级后）。
/// </summary>
public sealed class ElderCodex : ScholarCard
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
            HoverTipFactory.FromPower<DexterityPower>(),
            HoverTipFactory.FromCard<ForbiddenBook>(IsUpgraded)
        ]);

    public ElderCodex()
        : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        // 每次打出 +2 张（能力牌可叠加，重复打出叠层）。
        await PowerCmd.Apply<ElderCodexPower>(
            choiceContext, owner.Creature, 2m, owner.Creature, this);
    }

    /// <summary>守藏：获得 1 点敏捷，然后变化为禁忌之书（升级版 → 升级版）。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await PowerCmd.Apply<DexterityPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);

        CardModel replacement = state.CreateCard(ModelDb.Card<ForbiddenBook>(), owner);
        if (IsUpgraded)
        {
            CardCmd.Upgrade(replacement);
        }

        await CardCmd.Transform(this, replacement);
    }
}
