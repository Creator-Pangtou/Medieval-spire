using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Utils;

// 守藏没有出牌事件。保留 Move 让敏捷和脆弱正常生效，避免伪造 CardPlay 触发出牌加成。
[HarmonyPatch(typeof(FastenPower), nameof(FastenPower.ModifyBlockAdditive))]
internal static class HoardBlock
{
    private static readonly AsyncLocal<Creature?> Recipient = new();

    internal static async Task GainAsync(Creature creature, decimal amount, bool fast)
    {
        var previous = Recipient.Value;
        Recipient.Value = creature;
        try
        {
            await CreatureCmd.GainBlock(creature, amount, ValueProp.Move, cardPlay: null, fast);
        }
        finally
        {
            Recipient.Value = previous;
        }
    }

    // 原版勒紧仅在来源牌非空时检查 Defend 标签。三张守藏格挡牌均非防御。
    [HarmonyPrefix]
    private static bool Prefix(Creature target, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay, ref decimal __result)
    {
        if (props != ValueProp.Move || cardSource != null || cardPlay != null ||
            !ReferenceEquals(Recipient.Value, target))
            return true;

        __result = 0m;
        return false;
    }
}
