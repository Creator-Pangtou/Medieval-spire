using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.PaladinCode.Character;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 屠杀（Massacre）——誓言牌。战斗开始时，若在牌组中，获得 2 点力量；
/// 赢得 1 场精英战斗后变化为「傲慢」。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class Massacre : PaladinVowCard
{
    /// <summary>衍生牌 hover：变化后的「傲慢」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromCard<Squander>()
    ];

    public override async Task BeforeCombatStart()
    {
        if (!IsInDeck) return;

        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature, 2m, Owner.Creature, this);
    }

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (!IsInDeck) return;
        if (SkipVictoryThisCombat)
        {
            SkipVictoryThisCombat = false;
            return;
        }
        if (room.RoomType != RoomType.Elite) return;

        await CardCmd.TransformTo<Squander>(this);
    }
}
