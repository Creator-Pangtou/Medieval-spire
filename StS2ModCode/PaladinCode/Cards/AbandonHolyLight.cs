using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.PaladinCode.Character;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 抛弃圣光（Abandon Holy Light）——誓言牌。
/// 赢得 1 场 Boss 战斗后，额外获得 1 个遗物奖励，并变化为「堕落之魂」。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class AbandonHolyLight : PaladinVowCard
{
    /// <summary>衍生牌 hover：Boss 胜利后的「堕落之魂」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        RelicRewardTip,
        HoverTipFactory.FromCard<FallenSoul>()
    ];

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (!IsInDeck || room.RoomType != RoomType.Boss) return;

        room.AddExtraReward(Owner, new RelicReward(Owner));

        await CardCmd.TransformTo<FallenSoul>(this);
    }
}
