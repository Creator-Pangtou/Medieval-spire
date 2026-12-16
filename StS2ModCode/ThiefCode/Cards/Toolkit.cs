using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.StS2ModCode;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 作案工具（Toolkit）—— 1 费罕见技能，**多人模式专属**。消耗。
/// 从三件**稀有工具**里选一件，给**所有玩家**（含自己）各发一张（本卡升级后发的是**升级过的**工具）。
///
/// ## 选一件：三选一界面
/// 走 `CardSelectCmd.FromChooseACardScreen`（本体的「发现」、我们的「即兴表演」同款）——
/// 候选是 <see cref="ThiefTool.ToolsInPool"/> 里 `ToolRarity == CardRarity.Rare` 的那三件
/// （软底鞋 / 万能钥匙 / 爪钩），**造实例**上界面（原型不能直接上选牌界面，见「即兴表演」的注释）。
/// 不想选就不能选：本卡没有 `canSkip`。
///
/// ## 发给所有人：照抄本体「彼岸一瞥」（GlimpseBeyond）
/// `CombatState.GetTeammatesOf(自己)`（**含自己** ✓）→ 逐个 `combatState.CreateCard(选中工具的原型, 那一名玩家)`
/// → `CardPileCmd.AddGeneratedCardsToCombat([工具], PileType.Hand, creator: 我)`
/// → **只在本地玩家那一份上** `CardCmd.PreviewCardPileAdd`。
/// （pile 是按 `card.Owner` 找的，所以造卡时 Owner 必须就是收牌的那个人。）
///
/// ⓘ 工具是**无色 token**、带**消耗**：发出去的那张打掉就没了，
///   所以"全队各拿一件"是实打实的一轮爆发，不会永久留在牌组里。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/toolkit.png` + `big/`。
/// </summary>
public sealed class Toolkit : ThiefCard
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到「工具」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    public Toolkit()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //① 三件稀有工具里选一件（造实例上界面；没选中就什么都不发）。
        List<CardModel> offered =
        [
            .. ThiefTool.ToolsInPool()
                .Where(tool => tool.ToolRarity == CardRarity.Rare)
                .Select(tool => combatState.CreateCard(tool, owner))
        ];
        if (offered.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 作案工具找不到任何稀有工具，本卡不生效。");
            return;
        }

        if (await CardSelectCmd.FromChooseACardScreen(choiceContext, offered, owner) is not { } picked)
        {
            return;
        }

        //② 给所有玩家（含自己）各发一份；本卡升级过 → 发出去的是升级过的工具。
        CardModel canonical = picked.CanonicalInstance;

        foreach (Creature teammate in combatState.GetTeammatesOf(owner.Creature)
                     .Where(c => c is { IsAlive: true, IsPlayer: true }))
        {
            if (teammate.Player is not { } ally) continue;

            CardModel tool = combatState.CreateCard(canonical, ally);
            if (IsUpgraded) CardCmd.Upgrade(tool, CardPreviewStyle.None);

            IReadOnlyList<CardPileAddResult> results = await CardPileCmd.AddGeneratedCardsToCombat(
                [tool], PileType.Hand, owner);

            if (LocalContext.IsMe(teammate)) CardCmd.PreviewCardPileAdd(results);
        }
    }
}
