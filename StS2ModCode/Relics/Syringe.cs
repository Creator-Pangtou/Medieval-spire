using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Character;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 注射器（Syringe）——瘟疫医生的罕见遗物。
/// 每回复 10 点生命值，对所有敌人造成 10 点伤害。
///
/// 实现要点：
///  - 回血判定 = <c>AfterCurrentHpChanged</c> 的 delta &gt; 0（**全模组统一口径**）：
///    引擎传的是请求量而非实际回血量，**溢出部分照样计入**——见 BloodArmorPower 的说明。
///  - 累计回血量用 [SavedProperty] **int 属性**持久化：跨战斗、跨存档保留（计数器不清零）。
///    两个硬约束（都是踩过的坑，别再改回去）：
///      ① 必须是**属性**——引擎 SavedPropertiesTypeCache.CachePropertiesForType 只枚举
///         `type.GetProperties()`，打在**字段**上的 [SavedProperty] 永远不会被保存/恢复（静默丢数据）。
///      ② 类型必须在引擎白名单内：int / int[] / 枚举 / ModelId / bool / string / 卡牌。
///         **decimal 不在白名单**——存档序列化会直接 throw JsonException
///         （SavedProperties.FromInternal），而存档时机在「点地图节点 → ClearScreens → SaveRun →
///         进房间 → FadeIn」之间，异常会让 FadeIn 永不执行 = **永久黑屏**（v1.1.9 beta 包实测）。
///         血量变化本来就是整数，故对外存 int，内存里仍用 decimal 累计。
///  - 每满 10 点扣 10 并触发一次全体伤害，余数继续累计；一次回血 &gt; 10 点可多次触发。
///  - 只统计战斗内回血；战斗外（篝火/事件等）回血不计——那个时机没有敌人可打，扣余数等于白吃。
///  - 伤害不吃力量（ValueProp.Unpowered，同疫病结算/荆棘）。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class Syringe : StS2Relic
{
    /// <summary>触发阈值：每回复这么多点生命触发一次。</summary>
    private const decimal Threshold = 10m;

    /// <summary>每次触发的伤害量。</summary>
    private const decimal DamageAmount = 10m;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    // 徽标显示当前已累计的回血量（满 Threshold 触发后归零重计）。
    public override bool ShowCounter => true;

    public override int DisplayAmount => (int)_healPool;

    /// <summary>内存里的累计回血量（沿用 decimal 口径；实际取值恒为整数）。</summary>
    private decimal _healPool;

    /// <summary>跨战斗保留的累计回血量（余数部分，满 Threshold 即触发并扣减）。
    /// 必须是**属性**、且类型必须在引擎白名单内——见类注释里的两个硬约束。</summary>
    /// 属性名即存档键（SavedProperties.FromInternal 取 item.Name）→ 加 mod 前缀防多 mod 串档。
    [SavedProperty]
    private int StS2Mod_HealPool
    {
        get => (int)_healPool;
        set
        {
            AssertMutable();
            _healPool = value;
        }
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        // delta > 0 = 回血；只处理自己（遗物 Owner 是 Player，生物是其 Owner.Creature）。
        if (creature != Owner.Creature || delta <= 0m) return;

        //这个钩子在**战斗外**也会派发到遗物（RunState.IterateHookListeners 在 combatState == null 时
        //照样包含遗物），而篝火/事件回血没有敌人可打——先判战斗，别把余数白白吃掉。
        if (Owner.Creature.CombatState is not { } combat) return;

        //回血可能发生在事件/结算这类「房间切换零容错区」附近：异常一律吞掉并记日志，
        //绝不能让它把过图流程炸掉（同 SachetRelic 休息处选项的兜底范式）。
        try
        {
            await Trigger(combat, delta);
        }
        catch (System.Exception e)
        {
            Godot.GD.PushError($"[StS2Mod] 注射器触发异常（已吞掉，避免影响过图/结算）: {e}");
        }
    }

    private async Task Trigger(ICombatState combat, decimal delta)
    {
        _healPool += delta;

        while (_healPool >= Threshold)
        {
            _healPool -= Threshold;
            Flash();

            foreach (Creature enemy in combat.Creatures.Where(c => c.Side == CombatSide.Enemy && c.IsAlive).ToList())
            {
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), enemy, DamageAmount, ValueProp.Unpowered, Owner.Creature, null, null);
            }
        }

        InvokeDisplayAmountChanged();
    }
}
