using MedievalSpire.CardEffects;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 病入膏肓（能量部分，buff）：每回合开始时，获得等同层数（Amount）的能量。
/// Counter：状态栏显示每回合能量（1 基础 / 2 升级），重复打出叠加。
/// 疫病代价见 <see cref="TerminalIllnessCursePower"/>（独立 debuff）。
/// </summary>
public sealed class TerminalIllnessPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player.Creature != Owner) return;

        CombatFlourish.PulseHeart(Owner,false);
        await PlayerCmd.GainEnergy(Amount, player);
    }
}
