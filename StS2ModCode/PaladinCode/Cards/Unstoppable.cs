using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 所向披靡（Unstoppable）——罕见技能，誓言牌显示（可正常进奖励/商店）。
///
/// 战斗结束时，如果**本场战斗**实际失去的生命值不超过 8，获得 4 点最大生命值，
/// 并把这张牌从牌组中永久移除。
///
/// 只统计本场战斗的掉血：`BeforeCombatStart` 清零，`AfterCurrentHpChanged`
/// （run 级广播，牌组里的牌也会收到）累计 delta &lt; 0 的部分。
/// 格挡/韧性挡掉的伤害不产生实际掉血，自然不计；战斗外的掉血也不计。
/// </summary>
public sealed class Unstoppable : PaladinCard, IVowCard
{
    private const int AllowedHpLoss = 8;
    private const int MaxHpGain = 4;

    private int _hpLostThisCombat;

    public override string? CustomBannerMaterialPath =>
        "res://materials/cards/banners/card_banner_quest_mat.tres";

    public override Texture2D? CustomFrame => ResourceLoader.Load<Texture2D>(
        ImageHelper.GetImagePath("atlases/ui_atlas.sprites/card/card_frame_quest_s.tres"),
        null,
        ResourceLoader.CacheMode.Reuse);

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    public Unstoppable()
        : base(-1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    private bool IsInDeck => Pile?.Type == PileType.Deck;

    public override Task BeforeCombatStart()
    {
        // 只算本场战斗：战斗外（事件、休息处等）的掉血不跨场累计。
        _hpLostThisCombat = 0;
        return Task.CompletedTask;
    }

    public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (!IsInDeck || Owner is not { } owner || creature != owner.Creature) return Task.CompletedTask;
        if (delta >= 0) return Task.CompletedTask;
        if (owner.Creature.IsDead) return Task.CompletedTask;

        _hpLostThisCombat += (int)Math.Ceiling(-delta);
        return Task.CompletedTask;
    }

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        if (!IsInDeck || Owner is not { } owner || owner.Creature.IsDead) return;
        if (_hpLostThisCombat > AllowedHpLoss) return;

        await CreatureCmd.GainMaxHp(owner.Creature, MaxHpGain);
        await CardPileCmd.RemoveFromDeck(this);
    }
}
