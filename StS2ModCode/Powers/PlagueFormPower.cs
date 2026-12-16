using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Extensions;

#if BETA
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Vfx.Forms;
using StS2Mod.StS2ModCode.Vfx;
#endif

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 瘟疫形态（Plague Form）：每当自身失去生命值或回复生命值时，所有敌人获得等同层数的疫病。
/// 保留型 power（不随回合消失）。
///
/// 判定只看 <c>AfterCurrentHpChanged</c> 的 delta≠0：**不取数值**，所以
/// "溢出回复算不算"与它无关（需要数值的那几处——血铠/血针/注射器——统一**计入溢出**，
/// 见 BloodArmorPower 的说明）。
/// </summary>
public sealed class PlagueFormPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    //Counter：状态栏显示层数（6），重复打出叠加增强。
    public override PowerStackType StackType => PowerStackType.Counter;

#if BETA
    /// <summary>本体恶魔形态同款的持久形态虚影；beta 0.113 才有 NFormVfx/NDemonFormVfx。</summary>
    private NDemonFormVfx? _vfx;

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _vfx = PlagueFormVfx.TryCreate(Owner);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        PlagueFormVfx.Dismiss(_vfx);
        _vfx = null;
        return Task.CompletedTask;
    }
#endif

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        //只处理自己的生命值变化（失去或回复均触发）；0 变化忽略。
        if (creature != Owner || delta == 0m) return;

#if BETA
        // 每次实际掉血/回血时让形态特效的粒子再爆一次（对应恶魔形态的 OnEffectTriggered）。
        _vfx?.OnEffectTriggered();
#endif

        if (Owner.CombatState is not { } combatState) return;

        //所有存活敌人各获得 Amount 层疫病（固定层数，由卡牌传入）。
        foreach (Creature enemy in combatState.GetOpponentsOf(Owner).Where(e => e.IsAlive).ToList())
        {
            await PowerCmd.Apply<PlaguePower>(new ThrowingPlayerChoiceContext(), enemy, Amount, Owner, null);
        }
    }
}
