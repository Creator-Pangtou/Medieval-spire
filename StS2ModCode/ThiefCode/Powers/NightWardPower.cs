using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 「黑夜护佑」的载体：**回合结束时，每拥有 1 点预谋值，获得 <see cref="PowerModel.Amount"/> 点格挡**。
///
/// ## 与「黑色斗篷」的分工（两张都是"预谋换格挡"，但形状不同）
///  · 黑色斗篷：预谋值**变化时**给**固定层数**的格挡（次数多、单次少）；
///  · 本 power：**回合结束时按当前预谋值结算一次**（"攒了多少就换多少"）。
/// 所以它奖励的是"憋着不打、把预谋从这一回合带到防守端"—— 和"打一发清空"的核心节奏正好形成另一种打法。
///
/// ## 触发时机
/// `AfterSideTurnEnd` + `participants.Contains(Owner)`：**只在自己的回合结束时**结一次
/// （这个钩子双方回合都会广播；用 `participants` 判而不是判 `side`，与「变装」「本回合」那批一致）。
/// 结算出来的格挡**留给敌方回合**（格挡本来就跨回合存在），所以它是一张防守牌。
///
/// ## 层数的含义
/// 层数 = **每 1 点预谋值给多少格挡**（卡打出时把设计稿那个 `2` 作为层数传进来），
/// 总格挡 = `Amount × 当前预谋值`。打两张就是每点给 2+2 点。
///
/// ⚠️ 预谋为 0 时不结算（`Amount × 0 = 0`，加了也是空操作，还容易在日志/动画上吵一下）。
/// </summary>
public sealed class NightWardPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每 1 点预谋值给多少格挡。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        //只在自己的回合结束时结算（该钩子双方回合都会广播）。
        if (!participants.Contains(Owner)) return;

        if (Owner.Player is not { } player) return;

        int points = Premeditation.Current(player);
        if (points <= 0) return;

        //格挡来自 power 而不是卡本身 → Unpowered（与「黑色斗篷」同口径）。
        await CreatureCmd.GainBlock(Owner, Amount * points, ValueProp.Unpowered, null);
    }
}
