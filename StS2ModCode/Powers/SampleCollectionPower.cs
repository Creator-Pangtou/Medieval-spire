using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 采集样本：每当施加减益（debuff）时，获得等同层数的格挡。
/// 通过 AfterPowerAmountChanged 钩子监听：applier 是自己且目标是任一生物，且施加的是减益。
/// </summary>
public sealed class SampleCollectionPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        //我只监听自己作为施加者、且是真减益的场合。
        if (applier != Owner) return;
        //按"本次增量"判定（原版 ArtifactPower/UnsettlingLamp 同款口径）：
        //对敌人压低其力量/敏捷（amount 为负）也算施加减益；把负力敏往上抬不算。
        if (!power.IsDebuffAmount(amount)) return;
        //临时型（延缓）：层数变化只是记账，跳过避免重复计数。
        if (power is ITemporaryPower) return;

        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, null, fast: true);
    }
}