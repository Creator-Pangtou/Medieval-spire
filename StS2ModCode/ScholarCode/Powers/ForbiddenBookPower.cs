using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 禁忌之书：**战斗结束后，额外掉落 N 个遗物**（N = 层数，每次打出 +1）。
///
/// 照本体「禁忌魔典」`ForbiddenGrimoirePower` / 遗物「黑星」：
/// `AfterCombatEnd(CombatRoom)` → `room.AddExtraReward(player, new RelicReward(player))`。
/// **可见 power**（2026-11-30 作者补了 `arts/禁忌之书-power.PNG` 后改为进 buff 栏，
/// 层数 = 战斗结束时额外掉落的遗物数；本体 `ForbiddenGrimoirePower` 同样可见）。
/// </summary>
public sealed class ForbiddenBookPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override Task AfterCombatEnd(CombatRoom room)
    {
        if (Owner.Player is not { } player) return Task.CompletedTask;

        int count = (int)Amount;
        for (int i = 0; i < count; i++)
        {
            room.AddExtraReward(player, new RelicReward(player));
        }

        return Task.CompletedTask;
    }
}
