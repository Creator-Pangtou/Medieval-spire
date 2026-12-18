using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 血铠：每当回复生命值时，获得等量格挡。**可叠加**——Amount 存层数，
/// 层数即倍率（2 层 = 回血量的两倍格挡），状态栏显示的就是它。
/// 由血铠卡每次打出叠 1 层（<c>PowerStackType.Counter</c>）。
/// 回血判定用 <c>AfterCurrentHpChanged</c> 的 delta&gt;0（**全模组统一口径**）：
/// 引擎传的是**请求量**而不是实际回血量（<c>CreatureCmd.Heal</c> 里
/// <c>Math.Min(amount, MaxHp - CurrentHp)</c> 只喂统计 HpHealed，广播给钩子的仍是 amount），
/// 所以**溢出部分照样计入**——满血时用回血效果也照样给格挡，这是作者确认过的预期行为。
/// 血针 / 注射器同样如此，别在任何一处"顺手"加封顶。
/// </summary>
public sealed class BloodArmorPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        // delta > 0 = 回血；按倍率获得格挡。
        if (creature != Owner || delta <= 0m) return;

        //Unpowered = 来自能力/遗物/药水的格挡：不吃敏捷加成，也不被脆弱削减
        //（引擎判据 IsPoweredCardOrMonsterMoveBlock = HasFlag(Move) && !HasFlag(Unpowered)）。
        decimal gained = await CreatureCmd.GainBlock(Owner, delta * Amount, ValueProp.Unpowered, null);
        if (gained > 0) CombatFlourish.Clot(Owner, gained);
    }
}