using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 八分音符（Eighth Note）——2（1）费能力（罕见）。
/// 每打出 8 张牌，获得 1 点能量。
///
/// 与「四分音符」（2 费技能、获得 2（3）点格挡 4 次）是同一套时值命名的伙伴：
/// 那张是节拍上的小块格挡，这张是节拍上的小块能量。牌转得快的时候等于白捡几费。
///
/// 计数**跨回合累积**（见 <see cref="EighthNotePower"/> 的说明），
/// 且不计复制品——「卡农」重放出来的牌不算数。
///
/// 升级只改费用（2 → 1）。层数 = 每次触发给几点能量。
/// </summary>
public sealed class EighthNote : BardCard
{
    public EighthNote()
        : base(2, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<EighthNotePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：费用 2 → 1（每 8 张牌的能量不变）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
