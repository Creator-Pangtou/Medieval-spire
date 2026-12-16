using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 注魔（Imbue）——普通**技能**：1 费（2026-12-03 作者改稿）。
/// **抽 1 张牌，随机升级 2（3）张手牌。**
///
/// 随机升级走 `Rng.CombatCardSelection`（与进步/擦亮同一条流，多人一致）；
/// 候选只含 `IsUpgradable` 的手牌，抽中后从候选里移除（不会同一张升两次）；
/// 可升级手牌不足时能升多少升多少。升级走 `CardCmd.Upgrade`（内部只处理可升级牌）。
/// </summary>
public sealed class Imbue : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Upgrades", 2m)
    ];

    public Imbue()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        //抽 1 张牌（固定；升级只加随机升级张数）。
        await CardPileCmd.Draw(choiceContext, 1, owner);

        int times = DynamicVars["Upgrades"].IntValue;
        List<CardModel> candidates = PileType.Hand.GetPile(owner).Cards
            .Where(c => c.IsUpgradable)
            .ToList();

        for (int i = 0; i < times && candidates.Count > 0; i++)
        {
            CardModel? card = owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (card is null) break;

            candidates.Remove(card);
            CardCmd.Upgrade(card);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars["Upgrades"].UpgradeValueBy(1m);
}
