using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Powers;

/// <summary>层数即每回合首次落幕时获得的能量。叠层不刷新本回合的触发机会。</summary>
public sealed class LingeringEchoPower : BardPower
{
    private sealed class Data
    {
        public int LastTriggeredTurn = -1;
    }

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override object InitInternalData() => new Data();

    public override async Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword)
    {
        if (keyword != BardKeywords.Finale || Owner.Player is not { } player
            || player.PlayerCombatState is not { } state) return;

        // 直接按持有者回合编号判重，避免回合初自动出牌与重置钩子的先后顺序影响结算。
        Data data = GetInternalData<Data>();
        if (data.LastTriggeredTurn == state.TurnNumber) return;

        // 先记账，避免合奏形态的多次广播或回能引起的嵌套结算重复给能量。
        data.LastTriggeredTurn = state.TurnNumber;
        await PlayerCmd.GainEnergy(Amount, player);
    }
}
