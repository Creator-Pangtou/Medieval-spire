using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 进取：**本场战斗中，其他玩家生成的卡牌会被升级**。
///
/// 用本体 <c>AfterCardGeneratedForCombat(card, creator)</c>：
///   · 只认 `creator` 是**其他玩家**（`creator != Owner.Player`；null 是遗物/系统生成，不认）；
///   · 只升级可升级且尚未升级的牌（重复打出/多人各挂一份也不会重复升级）；
///   · 钩子在卡牌进入牌堆之后、所有客户端都会跑；`CardCmd.Upgrade` 同步执行，联机一致。
///
/// 单层（Single）：效果是开关，不叠层。
/// </summary>
public sealed class EnterprisePower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override Task AfterCardGeneratedForCombat(CardModel card, Player? creator)
    {
        if (Owner.Player is not { } ownerPlayer) return Task.CompletedTask;
        if (creator is null || creator == ownerPlayer) return Task.CompletedTask;
        if (!card.IsUpgradable || card.IsUpgraded) return Task.CompletedTask;

        CardCmd.Upgrade(card, CardPreviewStyle.None);
        return Task.CompletedTask;
    }
}
