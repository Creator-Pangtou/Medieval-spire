using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ScholarCode.Keywords;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 终焉（Finality）——稀有技能，**法术**：99 费（2026-11-29 作者从 10 改回 99）。
/// **斩杀一个（所有）非 Boss 敌人。将这张牌从你的牌组中移除。**
///
/// · 升级把「一个」变成「所有」（`TargetType` 随升级切换）；
/// · **Boss 战整场不生效**（引擎没有单体 boss 标记，按 `Encounter.RoomType == Boss` 判定）；
/// · 斩杀走普通 `CreatureCmd.Kill(force: false)`（尊重死亡保护；玩家的妖精瓶是玩家侧保命，与本卡无关）；
/// · 打出后把**牌组里的本体**移除（`DeckVersion`，照本体 `DeprecatedCard`/`SpoilsMap` 的做法）；
/// · **自带王室认证附魔**（<see cref="RoyallyApproved"/>：固有 + 保留），在所有获得的途径
///   （奖励/商店/事件/初始牌组）通过 `AfterCreated` 自动附上；
/// · 禁止战斗内随机生成（`CanBeGeneratedInCombat = false`），所以魔匣/法术典籍/变形卷轴都不会印它。
/// </summary>
public sealed class Finality : ScholarCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [ScholarKeywords.Spell];

    /// <summary>升级后从单体变成全体（高亮/目标选择随之切换）。</summary>
    public override TargetType TargetType => IsUpgraded ? TargetType.AllEnemies : TargetType.AnyEnemy;

    /// <summary>
    /// 王室认证的 hover：**只在没有真实附魔时补**（百科里的典范模型）。
    /// 实机里的终焉由 `AfterCreated` 挂真附魔，附魔自己的 HoverTips 会进卡面，
    /// 这里返回 base 避免重复。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        Enchantment is null
            ? base.ExtraHoverTips.Concat(HoverTipFactory.FromEnchantment<RoyallyApproved>())
            : base.ExtraHoverTips;

    public Finality()
        : base(99, CardType.Skill, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    /// <summary>自带王室认证附魔（固有 + 保留）。</summary>
    public override void AfterCreated()
    {
        base.AfterCreated();

        try
        {
            if (Enchantment is null)
            {
                CardCmd.Enchant<RoyallyApproved>(this, 1m);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 终焉附魔失败: {e.Message}");
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        bool bossEncounter = state.Encounter?.RoomType == RoomType.Boss;
        if (!bossEncounter)
        {
            if (IsUpgraded)
            {
                foreach (Creature enemy in state.HittableEnemies.ToList())
                {
                    if (enemy.IsAlive)
                    {
                        await CreatureCmd.Kill(enemy);
                    }
                }
            }
            else if (cardPlay.Target is { IsAlive: true } target)
            {
                await CreatureCmd.Kill(target);
            }
        }

        if (DeckVersion is { } deckCard && deckCard.Pile?.Type == PileType.Deck)
        {
            DeckVersion = null;
            await CardPileCmd.RemoveFromDeck(deckCard);
        }
    }
}
