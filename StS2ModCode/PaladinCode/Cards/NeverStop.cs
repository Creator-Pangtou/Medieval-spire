using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 永不停歇（Never Stop）——普通技能，誓言牌显示（可正常进奖励/商店）。
///
/// 战斗开始时，若在牌组中，获得 2 点力量（和「屠杀」同款）。
/// 在休息处**选择休息回血**后：回血结算完，把牌组里所有「永不停歇」移除。
/// 只处理牌组本体卡；战斗克隆不重复触发（`Pile.Type == Deck` 闸）。
/// </summary>
public sealed class NeverStop : PaladinCard, IVowCard
{
    /// <summary>卡框贴图与名字横幅都用 Quest 的，和未竟之路/矢志不渝一致。</summary>
    public override string? CustomBannerMaterialPath =>
        "res://materials/cards/banners/card_banner_quest_mat.tres";

    public override Texture2D? CustomFrame => ResourceLoader.Load<Texture2D>(
        ImageHelper.GetImagePath("atlases/ui_atlas.sprites/card/card_frame_quest_s.tres"),
        null,
        ResourceLoader.CacheMode.Reuse);

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public NeverStop()
        : base(-1, CardType.Skill, CardRarity.Common, TargetType.None)
    {
    }

    private bool IsInDeck => Pile?.Type == PileType.Deck;

    public override async Task BeforeCombatStart()
    {
        if (!IsInDeck) return;

        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature, 2m, Owner.Creature, this);
    }

    /// <summary>
    /// 正常休息处选择「休息」回血后触发：先回血（Hook 调用点在 Heal 之后），
    /// 再把牌组里所有永不停歇一起移除。Mend / 事件模仿的休息不触发。
    /// </summary>
    public override async Task AfterRestSiteHeal(Player player, bool isMimicked)
    {
        if (isMimicked) return;
        if (!NeverStopManager.IsNormalRestHeal(player)) return;
        if (player != Owner || !IsInDeck) return;

        List<NeverStop> copies = player.Deck.Cards.OfType<NeverStop>().ToList();
        if (copies.Count == 0 || copies[0] != this) return;

        await CardPileCmd.RemoveFromDeck(
            copies.Cast<CardModel>().ToList(), showPreview: true);
    }
}
