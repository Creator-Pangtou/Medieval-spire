using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 磨炼（Tempering）——誓言牌。战斗开始时，若在牌组中，获得 2 点韧性；
/// 赢得 3 场普通战斗后变化为「信念」。
///
/// 进度存在 <see cref="PaladinVowCard.StS2Mod_VowProgress"/>（跨战斗/跨存档）。
/// 只处理牌组本体卡；普通战斗 = <see cref="RoomType.Monster"/>。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class Tempering : PaladinVowCard
{
    /// <summary>衍生牌 hover：变化后的「信念」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity),
        HoverTipFactory.FromCard<Faith>()
    ];

    /// <summary>卡面括号里的剩余普通战斗胜利数（3 - 已累计进度）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Remaining", 3m)
    ];

    protected override void OnVowProgressChanged()
    {
        if (!DynamicVars.ContainsKey("Remaining")) return;
        DynamicVars["Remaining"].BaseValue = Math.Max(0m, 3m - StS2Mod_VowProgress);
    }

    public override async Task BeforeCombatStart()
    {
        if (!IsInDeck) return;

        OnVowProgressChanged();
        await PowerCmd.Apply<TenacityPower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature, 2m, Owner.Creature, this);
    }

    /// <summary>读档/进房时刷新括号里的剩余胜利数（SavedProperty 恢复顺序的兜底）。</summary>
    public override Task AfterRoomEntered(AbstractRoom room)
    {
        if (IsInDeck) OnVowProgressChanged();
        return Task.CompletedTask;
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (!IsInDeck) return;
        if (SkipVictoryThisCombat)
        {
            SkipVictoryThisCombat = false;
            return;
        }
        if (room.RoomType != RoomType.Monster) return;

        StS2Mod_VowProgress++;
        if (StS2Mod_VowProgress < 3) return;

        await CardCmd.TransformTo<Faith>(this);
    }
}
