using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 信仰不灭（Undying Faith）——稀有技能，誓言牌显示（可正常进奖励/商店）。
///
/// 累计**挡下 300 点伤害**后，永久变化为〈神谕〉。
///
/// 牌组本体与战斗克隆各自记账（克隆在开战时复制本体的计数）：
///   · 牌组本体达成阈值 → 永久变化；
///   · 战斗中的克隆达成阈值 → 当场变成〈神谕〉，本场战斗就能用。
/// 计数写在牌的 <see cref="StS2Mod_FaithBlocked"/> 上，跨战斗/房间/存档保留。
/// </summary>
public sealed class UndyingFaith : PaladinCard, IVowCard
{
    private const int RequiredBlockedDamage = 300;

    private int _blockedDamage;

    public override string? CustomBannerMaterialPath =>
        "res://materials/cards/banners/card_banner_quest_mat.tres";

    public override Texture2D? CustomFrame => ResourceLoader.Load<Texture2D>(
        ImageHelper.GetImagePath("atlases/ui_atlas.sprites/card/card_frame_quest_s.tres"),
        null,
        ResourceLoader.CacheMode.Reuse);

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Remaining", Math.Max(0, RequiredBlockedDamage - _blockedDamage))
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Oracle>(),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public UndyingFaith()
        : base(-1, CardType.Skill, CardRarity.Rare, TargetType.None)
    {
    }

    [SavedProperty]
    public int StS2Mod_FaithBlocked
    {
        get => _blockedDamage;
        set
        {
            AssertMutable();
            _blockedDamage = value;
            RefreshRemaining();
        }
    }

    private bool IsInDeck => Pile?.Type == PileType.Deck;

    private void RefreshRemaining()
    {
        if (!DynamicVars.ContainsKey("Remaining")) return;
        DynamicVars["Remaining"].BaseValue = Math.Max(0, RequiredBlockedDamage - _blockedDamage);
    }

    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (IsInDeck) RefreshRemaining();
        return Task.CompletedTask;
    }

    public override Task BeforeCombatStart()
    {
        if (IsInDeck) RefreshRemaining();
        return Task.CompletedTask;
    }

    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (Owner is not { } owner || target != owner.Creature) return;
        if (result.BlockedDamage <= 0) return;

        // 只认"牌组本体"与"战斗克隆"；两者各自记账（克隆的计数在开战时复制自本体）。
        if (Pile is not { } pile) return;
        if (pile.Type != PileType.Deck && !pile.IsCombatPile) return;
        if (pile.Type == PileType.Play) return;

        StS2Mod_FaithBlocked += result.BlockedDamage;
        if (StS2Mod_FaithBlocked < RequiredBlockedDamage) return;

        // 达成阈值：本张立即变化。牌组卡 → 永久变化；
        // 战斗克隆 → 当场换成〈神谕〉，本场战斗就能用。
        await CardCmd.TransformTo<Oracle>(this);
    }
}
