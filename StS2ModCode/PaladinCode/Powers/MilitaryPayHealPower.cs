using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Rooms;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 军饷·**回复**：累积军饷（含升级版）的"回复生命值"那一半。
///
/// 每打出一张军饷，本 power 的层数就 += 这张牌面板上的回复量
/// （基础 6 / 升级 9）；战斗结束时如果荣耀为负，按层数一次性回复生命值。
/// 打多少张、基础版和升级版混着打，都只是往同一个层数里累加。
///
/// 与 <see cref="MilitaryPayMaxHpPower"/> 成对：军饷每次打出会同时挂这两个 power，
/// 战末按荣耀正负只结算对应的一边。
/// </summary>
public sealed class MilitaryPayHealPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 本场累积的回复量，不是"张数"。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        decimal glory = Owner.GetPower<GloryPower>()?.Amount ?? 0m;

        if (glory < 0m)
        {
            await CreatureCmd.Heal(Owner, Amount);
        }
    }
}
