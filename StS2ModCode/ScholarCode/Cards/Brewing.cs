using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 酝酿（Brewing）——罕见技能：1 费。
/// **选择至多 1（2）张手牌，为它们添加保留；下回合开始时，获得 1 点能量。**
/// （2026-11-29 作者重新设计；「添加保留」照本体「响指 Snap」的**添加词条方式**——
/// 选牌后用 `CardCmd.ApplyKeyword` 永久加 Retain 词条，不是单回合保留。
/// 选牌口径照「整理 Organize」：`CardSelectorPrefs(prompt, 0, N)`，至多 N 张、可取消。）
///
/// 升级：可选张数 1 → 2（`RetainCount` 变量）。
/// 下回合的能量走本体 <see cref="EnergyNextTurnPower"/>（AfterEnergyReset 时发放）。
/// </summary>
public sealed class Brewing : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("RetainCount", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(CardKeyword.Retain)
        ]);

    public Brewing()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        int maxRetain = DynamicVars["RetainCount"].IntValue;
        List<CardModel> candidates = PileType.Hand.GetPile(owner).Cards
            .Where(c => !c.Keywords.Contains(CardKeyword.Retain))
            .ToList();

        if (maxRetain > 0 && candidates.Count > 0)
        {
            // 照「整理」：至多 N 张（min=0，可取消）；候选比 N 少时引擎自然只提供这些。
            LocString prompt = new("cards", Id.Entry + ".selectionScreenPrompt");
            IEnumerable<CardModel> chosen = await CardSelectCmd.FromHand(
                choiceContext,
                owner,
                new CardSelectorPrefs(prompt, 0, maxRetain),
                filter: c => !c.Keywords.Contains(CardKeyword.Retain),
                source: this);

            foreach (CardModel card in chosen)
            {
                CardCmd.ApplyKeyword(card, CardKeyword.Retain);
            }
        }

        await PowerCmd.Apply<EnergyNextTurnPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["RetainCount"].UpgradeValueBy(1m);
}
