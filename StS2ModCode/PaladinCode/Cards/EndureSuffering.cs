using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 忍受苦痛（Endure Suffering）——普通技能，誓言牌显示（可正常进奖励/商店）。
///
/// 累计失去 50 点生命值后，永久变化为〈喋血寻仇〉。
///
/// **牌组本体和战斗克隆各自记账**：本体（PileType.Deck）的计数写进
/// <see cref="StS2Mod_SufferingHpLost"/>，跨战斗/房间/存档保留；战斗克隆在开战时
/// 复制本体的计数，战斗中同样累加——所以**战斗中达成阈值时，手牌/抽牌堆/弃牌堆里的
/// 那张会立刻变成〈喋血寻仇〉**（不必等战斗结束），牌组本体也在同一刻永久变化。
///
/// `AfterCurrentHpChanged` 是 run 级广播，牌组里的牌与战斗牌堆里的克隆都会收到；
/// delta &lt; 0 表示实际掉血（正数是治疗，忽略）。
/// </summary>
public sealed class EndureSuffering : PaladinCard, IVowCard
{
    private const int RequiredHpLoss = 50;

    private int _hpLost;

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
        new DynamicVar("Remaining", Math.Max(0, RequiredHpLoss - _hpLost))
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<BloodseekRevenge>()
    ];

    public EndureSuffering()
        : base(-1, CardType.Skill, CardRarity.Common, TargetType.None)
    {
    }

    [SavedProperty]
    public int StS2Mod_SufferingHpLost
    {
        get => _hpLost;
        set
        {
            AssertMutable();
            _hpLost = value;
            RefreshRemaining();
        }
    }

    private bool IsInDeck => Pile?.Type == PileType.Deck;

    private void RefreshRemaining()
    {
        if (!DynamicVars.ContainsKey("Remaining")) return;
        DynamicVars["Remaining"].BaseValue = Math.Max(0, RequiredHpLoss - _hpLost);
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

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (Owner is not { } owner || creature != owner.Creature) return;
        if (delta >= 0) return;
        if (owner.Creature.IsDead) return;

        // 只认"牌组本体"与"战斗克隆"；两者各自记账（克隆的计数在开战时复制自本体）。
        if (Pile is not { } pile) return;
        if (pile.Type != PileType.Deck && !pile.IsCombatPile) return;
        if (pile.Type == PileType.Play) return;

        int lost = (int)Math.Ceiling(-delta);
        if (lost <= 0) return;

        StS2Mod_SufferingHpLost += lost;
        if (StS2Mod_SufferingHpLost < RequiredHpLoss) return;

        // 达成阈值：本张立即变化。牌组卡 → 永久变化；
        // 战斗克隆 → 当场换成〈喋血寻仇〉，本场战斗就能抽到/打出。
        await CardCmd.TransformTo<BloodseekRevenge>(this);
    }
}
