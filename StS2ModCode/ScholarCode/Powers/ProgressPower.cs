using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 进步（Progress）：**每当你在战斗中升级一张卡牌，获得 N 点格挡**（N = 层数）。
///
/// 引擎没有"卡牌被升级"的钩子，所以由 <c>Patches/CardUpgradeNotifyPatch</c> 挂在
/// `CardModel.UpgradeInternal` 的 postfix 上广播：只认冒险中的战斗内升级
/// （升级预览克隆、牌组/篝火升级都不算），并把事件转给玩家身上的所有
/// <see cref="ProgressPower"/>。格挡走 `ValueProp.Unpowered`（纯面板值，不吃敏捷）。
///
/// 卡牌自己的「随机升级 1 张手牌」也会触发（先上 power、再升级），
/// 这是作者 2026-11-24 确认的口径。
/// </summary>
public sealed class ProgressPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>由升级补丁广播调用（同步入口，fire-and-forget 结算格挡）。</summary>
    internal void NotifyCardUpgraded(CardModel card)
    {
        if (Owner.Player is null) return;
        if (Owner.IsDead || Owner.CombatState is null) return;

        TaskHelper.RunSafely(GainBlockAsync());
    }

    private async Task GainBlockAsync()
    {
        if (Owner.IsDead || Owner.CombatState is null) return;

        Flash();
        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Unpowered, cardPlay: null);
    }
}
