using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 感染：每当自身获得减益时，获得 1 点力量。
/// 监听 AfterPowerAmountChanged：受到减益的是自己（power.Owner == Owner）。
/// </summary>
public sealed class CarapacePower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        //只在我自己受到减益时触发。
        if (power.Owner != Owner) return;
        //按"本次增量"判定（原版 ArtifactPower/UnsettlingLamp 同款口径）：
        //负数力量/敏捷被进一步压低（amount 为负）才算获得减益；负力敏被缓和（amount 为正）不算。
        if (!power.IsDebuffAmount(amount)) return;
        //临时型（延缓）：其层数变化只是记账，真正的力量增减由它镜像的内层力量触发，跳过避免重复计数。
        if (power is ITemporaryPower) return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, Amount, applier, cardSource);
    }
}