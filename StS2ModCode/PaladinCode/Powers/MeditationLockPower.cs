using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 「静坐」的隐藏标记：本回合被选中的那张牌**无法打出**。
///
/// 为什么不直接贴 `CardKeyword.Unplayable`：那个关键词没有"本回合"语义，
/// 得额外找时机删掉；而引擎的 `Hook.ShouldPlay`（本体「天鹅绒项圈」同款钩子）
/// 天然按回合生效——power 在拥有者回合结束时自灭，锁随之消失，下回合恢复可打出。
///
/// 只锁**具体那张战斗克隆**（`HashSet` 引用比较），不影响同名其他牌。
/// 纯本机 UI/出牌闸，不参与伤害/状态结算，也不会造成多人分叉：
/// 两端通过同一个同步的选牌结果各自 `Lock` 同一张卡。
/// </summary>
public sealed class MeditationLockPower : PaladinPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>纯标记，不叠层（同一回合打多张静坐只是多锁几张牌）。</summary>
    public override PowerStackType StackType => PowerStackType.Single;

    protected override bool IsVisibleInternal => false;

    private HashSet<CardModel> _locked = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// ⚠️ 基类 `PowerModel.DeepCloneFields` 只重建 DynamicVars，不会重建子类自己声明的
    /// 引用类型字段。`_locked` 如果被 canonical 与所有克隆共享，上回合锁过的牌会残留在
    /// canonical 的集合里；下回合新实例继续把这张牌当成"本回合不能打出"，玩家看到的是
    /// 「被静坐保留的牌一直不能打」——这正是 2026-11-21 报告的问题。
    /// 每个克隆必须拿到全新的集合。
    /// </summary>
    protected override void DeepCloneFields()
    {
        base.DeepCloneFields();
        _locked = new HashSet<CardModel>(ReferenceEqualityComparer.Instance);
    }

    /// <summary>把一张牌加入本回合的禁打名单。</summary>
    public void Lock(CardModel card) => _locked.Add(card);

    /// <summary>被锁的牌本回合不能被打出（手动/自动打出一律拦下）。</summary>
    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner != Owner.Player) return true;
        return !_locked.Contains(card);
    }

    /// <summary>拥有者回合结束时解锁（该钩子对双方回合都会广播，必须判 participants）。</summary>
    public override async Task AfterSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (!participants.Contains(Owner)) return;

        await PowerCmd.Remove(this);
    }
}
