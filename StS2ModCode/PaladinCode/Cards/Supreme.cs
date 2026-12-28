using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.PaladinCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 至高无上（Supreme）——稀有能力：2(1) 费，**翻倍荣耀的上下限以及当前荣耀层数**。
///
/// 上下限存在 <see cref="GloryHelper"/> 的战斗内数据里（默认 ±3，不挂任何 power）；
/// 这里各增加"当前值"一次，即 3→6、-3→-6。
///
/// 之后再翻倍当前荣耀（正负都翻）：走 <see cref="GloryHelper.AddAsync"/> 增加 `current`，
/// 它会在新的上下限内钳好；如果当前是 0，不创建荣耀 power。
/// </summary>
public sealed class Supreme : PaladinCard
{
    public Supreme()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Creature owner = Owner.Creature;

        // 上下限各自翻倍（传当前值 = 增加同等数量）；只改数值，不挂 power。
        GloryHelper.AddCap(owner, GloryHelper.Cap(owner));
        GloryHelper.AddFloor(owner, GloryHelper.Floor(owner));

        int current = owner.GetPower<GloryPower>()?.Amount ?? 0;
        if (current != 0)
        {
            await GloryHelper.AddAsync(choiceContext, owner, current, owner, this);
            int actual = owner.GetPower<GloryPower>()?.Amount ?? 0;
            if (actual != current * 2)
                MainFile.Logger.Warn($"[Supreme] Glory {current} -> {actual}, limits -{GloryHelper.Floor(owner)}..{GloryHelper.Cap(owner)}");
        }
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
