using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 找寻方向（Seek Direction）——罕见技能，誓言牌显示（可正常进奖励/商店）。
///
/// 进入 3 个 `?` 房间后从牌组移除，并给玩家记一笔「下一场战斗结束额外掉一个遗物」。
/// 计数挂在牌本体的 <see cref="StS2Mod_SeekDirectionRooms"/>，随牌存档；
/// 卡牌被移除后由 <see cref="SeekDirectionRewards"/> 的玩家账本接管，跨房间/存档保留。
///
/// `?` 房间用 <see cref="MapPointType.Unknown"/> 判定（不是 RoomType.Event）：
/// 一个 ? 节点可能解析成事件、战斗、商店或宝藏，仍然算一个 ? 房间。
/// </summary>
public sealed class SeekDirection : PaladinCard, IVowCard
{
    private const int RequiredRooms = 3;

    private int _rooms;

    /// <summary>卡框贴图与名字横幅都用 Quest 的，和未竟之路一致。</summary>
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
        new DynamicVar("Remaining", Math.Max(0, RequiredRooms - _rooms))
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        UnknownRoomTip,
        RelicRewardTip
    ];

    public SeekDirection()
        : base(-1, CardType.Skill, CardRarity.Uncommon, TargetType.None)
    {
    }

    [SavedProperty]
    public int StS2Mod_SeekDirectionRooms
    {
        get => _rooms;
        set
        {
            AssertMutable();
            _rooms = value;
            RefreshRemaining();
        }
    }

    private bool IsInDeck => Pile?.Type == PileType.Deck;

    private void RefreshRemaining()
    {
        if (!DynamicVars.ContainsKey("Remaining")) return;
        DynamicVars["Remaining"].BaseValue = Math.Max(0, RequiredRooms - _rooms);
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

    public override async Task BeforeRoomEntered(AbstractRoom room)
    {
        if (!IsInDeck) return;
        if (Owner.RunState.CurrentRoomCount > 1) return;
        if (Owner.RunState.CurrentMapPoint?.PointType != MapPointType.Unknown) return;

        StS2Mod_SeekDirectionRooms++;
        if (StS2Mod_SeekDirectionRooms < RequiredRooms) return;

        SeekDirectionRewards.AddPending(Owner, 1);
        await CardPileCmd.RemoveFromDeck(this);
    }
}
