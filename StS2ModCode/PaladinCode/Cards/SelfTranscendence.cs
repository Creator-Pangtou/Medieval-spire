using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 突破自我（Self-Transcendence）——誓言牌。
/// 赢得 1 场 Boss 战斗后，额外获得 1 次卡牌奖励，并变化为「神圣之躯」。
/// </summary>
[Pool(typeof(PaladinVowCardPool))]
public sealed class SelfTranscendence : PaladinVowCard
{
    /// <summary>衍生牌 hover：Boss 胜利后的「神圣之躯」。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        CardRewardTip,
        HoverTipFactory.FromCard<DivineBody>()
    ];

    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (!IsInDeck || room.RoomType != RoomType.Boss) return;

        room.AddExtraReward(
            Owner,
            EngineCompat.CreateCardReward(CardCreationOptions.ForRoom(Owner, room.RoomType), 3, Owner));

        await CardCmd.TransformTo<DivineBody>(this);
    }
}
