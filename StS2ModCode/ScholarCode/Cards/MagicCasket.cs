using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Character;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔匣（Magic Casket）——稀有技能，**法术**：X 费，消耗。
/// **随机释放 X 张（已升级的）法术牌。获得 X 层枯竭。**
///
/// · **X = 本次消耗的能量**（引擎按 X 费扣光）。
/// · 张数 = X + 智慧（设计稿：1 点智慧 → X+1 张）；卡面 X 是蓝色（受智慧影响）；
/// · **不会释放魔匣自己**（从候选里排除本卡）；
/// · 随机候选**固定取学者卡池**（`ModelDb.CardPool&lt;ScholarCardPool&gt;()`），不读当前角色池——
///   别的角色（盗贼/圣骑士…）拿到并打出这张牌时，也能找到「法术牌」正常释放
///   （2026-12-01 作者实机：盗贼打出无效，就是因为旧写法搜的是"当前角色的池"，而法术牌只在学者池里）；
/// · "临时复制"：每张都是 `CardFactory` 现造的**战斗克隆**，不入手、不进抽牌堆，
///   `ExhaustOnNextPlay = true` 打完即消耗，不会留在任何牌堆里；
/// · 升级版放出来的复制品也是**已升级**的（设计稿的「（已升级的）」）；
/// · **获得枯竭 = X + 智慧 层**（与释放张数同口径，2026-11-23 作者确认）。
///   层数在释放**前**就定好，期间如果放出奇思涨了智慧，不会反过来加枯竭。
/// </summary>
public sealed class MagicCasket : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [ScholarKeywords.Spell, CardKeyword.Exhaust];

    protected override bool HasEnergyCostX => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Spell)]);

    public MagicCasket()
        : base(-1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        // X = 已扣的能量（引擎按 X 费扣光）。
        int x = ResolveEnergyXValue();

        int count = x + (int)WisdomOf(this);
        if (count <= 0) return;

        List<CardModel> spells = ModelDb.CardPool<ScholarCardPool>()
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .Where(c => SpellRules.IsSpell(c) && !c.Id.Equals(Id))
            .ToList();
        if (spells.Count == 0) return;

        List<CardModel> copies = CardFactory
            .GetDistinctForCombat(owner, spells, count, owner.RunState.Rng.CombatCardGeneration)
            .ToList();

        foreach (CardModel copy in copies)
        {
            if (IsUpgraded)
            {
                CardCmd.Upgrade(copy);
            }

            copy.ExhaustOnNextPlay = true;
            await CardCmd.AutoPlay(choiceContext, copy, null);
        }

        // 副作用：获得与（计划）释放张数相同的枯竭。层数沿用前面定下的 count，
        // 不重新读智慧——释放过程中可能被奇思等牌加上智慧，不能事后追算。
        await PowerCmd.Apply<DepletionPower>(
            choiceContext, owner.Creature, count, owner.Creature, this);
    }
}
