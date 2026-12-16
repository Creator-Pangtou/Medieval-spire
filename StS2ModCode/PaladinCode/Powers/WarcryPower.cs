using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Powers;

/// <summary>
/// 怒号（Warcry）的计数载体——做法照本体「环绕轨道」<c>OrbitPower</c>：
///   · <see cref="PowerInstanceType.Instanced"/>：**每张怒号是一个独立实例**，各算各的；
///   · 层数存本次打出的卡面伤害（7 / 10），内部数据记已花费能量与已触发次数；
///   · 图标数字是**倒数**：还差几点能量触发（4 - 已花费 % 4）；
///   · `AfterEnergySpent`（无 choiceContext）里用 `BlockingPlayerChoiceContext` 走伤害管线，
///     伤害口径与「光环余波」一致：`ValueProp.Unpowered`、cardSource 传 null。
/// </summary>
public sealed class WarcryPower : PaladinPower
{
    /// <summary>每花费 4 点能量触发一次。</summary>
    private const int EnergyThreshold = 4;

    private sealed class Data
    {
        public int EnergySpent;
        public int TriggerCount;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>图标数字 = 还差几点能量（倒数，照环绕轨道）。</summary>
    public override int DisplayAmount => EnergyThreshold - GetInternalData<Data>().EnergySpent % EnergyThreshold;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.ForEnergy(this)
    ];

    protected override object InitInternalData() => new Data();

    public override async Task AfterEnergySpent(CardModel card, int amount)
    {
        try
        {
            if (Owner.Player is not { } player || card.Owner != player) return;
            if (amount <= 0) return;

            Data data = GetInternalData<Data>();
            data.EnergySpent += amount;

            int triggers = data.EnergySpent / EnergyThreshold - data.TriggerCount;
            if (triggers > 0 && Owner.CombatState is { } combatState)
            {
                data.TriggerCount += triggers;
                Flash();

                List<Creature> enemies = [.. combatState.HittableEnemies];
                if (enemies.Count > 0)
                {
                    for (int i = 0; i < triggers; i++)
                    {
                        await EngineCompat.DamageAsync(new BlockingPlayerChoiceContext(), enemies, Amount, ValueProp.Unpowered, Owner, null, null);
                    }
                }
            }

            // 显示数字最后刷新（照环绕轨道）。
            InvokeDisplayAmountChanged();
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] Warcry energy-spent handler failed: {e.Message}");
        }
    }
}
