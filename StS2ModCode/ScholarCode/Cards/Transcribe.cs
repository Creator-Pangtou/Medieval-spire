using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 抄录（Transcribe）——罕见技能：1 费，**选择一张手牌，为其添加：法术**。消耗。
/// **升级后去掉消耗。**
///
/// 被添加词条的牌：
///   · 立刻获得法术的全部通用规则——透支（可超能量打出）、枯竭禁打、法术 hover
///     （见 `Patches/SpellKeywordPatches` 与 <see cref="SpellRules"/>）；
///   · 非学者牌没有 ScholarCard 的结算路径，所以额外挂一个隐藏的
///     <see cref="OverdraftWatchPower"/> 负责把透支换成枯竭。
/// 战斗结束后手牌回到牌组，词条改动随战斗克隆一起丢弃（不会污染存档牌组）。
/// </summary>
public sealed class Transcribe : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Spell)]);

    public Transcribe()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        CardModel? chosen = (await CardSelectCmd.FromHand(
            choiceContext,
            owner,
            new CardSelectorPrefs(new LocString("cards", Id.Entry + ".selectionScreenPrompt"), 1),
            filter: c => !SpellRules.IsSpell(c),
            source: this)).FirstOrDefault();
        if (chosen is null) return;

        CardCmd.ApplyKeyword(chosen, ScholarKeywords.Spell);

        if (chosen is not ScholarCard)
        {
            await PowerCmd.Apply<OverdraftWatchPower>(
                choiceContext, owner.Creature, 1m, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => RemoveKeyword(CardKeyword.Exhaust);
}
