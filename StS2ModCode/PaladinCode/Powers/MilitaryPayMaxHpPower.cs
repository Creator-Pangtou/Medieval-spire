using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Rooms;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 军饷·**最大生命**：累积军饷（含升级版）的"加最大生命值"那一半。
///
/// 每打出一张军饷，本 power 的层数就 += 这张牌面板上的最大生命值
/// （基础 2 / 升级 3）；战斗结束时如果荣耀为正，按层数一次性获得最大生命值。
/// 打多少张、基础版和升级版混着打，都只是往同一个层数里累加——这就是「可叠加」。
///
/// 与 <see cref="MilitaryPayHealPower"/> 成对：军饷每次打出会同时挂这两个 power，
/// 战末按荣耀正负只结算对应的一边（另一边本场没用上，随战斗结束清掉）。
/// </summary>
public sealed class MilitaryPayMaxHpPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 本场累积的最大生命值，不是"张数"。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        decimal glory = Owner.GetPower<GloryPower>()?.Amount ?? 0m;

        if (glory > 0m)
        {
            await CreatureCmd.GainMaxHp(Owner, Amount);
        }
    }
}
