using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Patches;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 练习（Practice）——1（0）费技能，罕见卡。
/// 从你的手牌中选择 1 张**攻击牌或技能牌**，为其添加“熟练：费用 -1”（本场战斗永久）。消耗。
/// （2026-12-02 作者口径：候选限定攻击/技能牌——与加费/加格挡的熟练效果对齐。）
/// </summary>
public sealed class Practice : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PlagueDoctorKeywords.Mastery)
    ];

    public Practice()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //选一张手牌（2026-12-02 作者口径：只限攻击牌或技能牌）。
        var selection = (await CardSelectCmd.FromHand(
            choiceContext,
            Owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1, 1),
            card => card.Type is CardType.Attack or CardType.Skill,
            this)).ToList();
        if (selection.Count == 0) return;

        //标记该卡获得"熟练：本牌费用 -1"（描述追加"熟练"文本）。
        //不立刻减费——被影响卡**打出时**触发熟练（每次打出费用 -1 × 精通次数，本场永久叠加），
        //由 PracticeMasteryCostPatch（Hook.AfterCardPlayed postfix）执行。
        PracticeMastery.Practiced[selection[0]] = true;
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0。
        EnergyCost.UpgradeBy(-1);
    }
}