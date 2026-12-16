using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Character;
using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 战旗（Battle Banner）——圣骑士专属罕见遗物（Uncommon）。
/// 你每失去 10 点生命值，就对所有敌人造成 10 点伤害。
///
/// 计数形制照本体遗物「音叉」（<c>TuningFork</c>）：
///   · `ShowCounter => true` + `DisplayAmount` 显示累计量（0~9）；
///   · `[SavedProperty]` 存累计（**必须是属性 + int**，见 SavedProperty 硬约束）——
///     跨战斗、跨读档保留余数（例如上场掉了 7 点，这场再掉 3 点就触发）；
///   · 差 1 点触发时图标变 Active（金光）。
///
/// 掉血口子用 `AfterCurrentHpChanged`（delta &lt; 0 才计，和十字吊坠/忍受苦痛同一口径），
/// 只在战斗内累计；伤害是遗物来源：`ValueProp.Unpowered`、cardSource 传 null，
/// 多个 10 点在一段掉血里跨过时逐次结算。`AfterCurrentHpChanged` 没有 choiceContext，
/// 照本体惯例造 `BlockingPlayerChoiceContext`。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class BattleBanner : PaladinRelic
{
    /// <summary>每累计这么多点生命损失触发一次。</summary>
    private const int HpLossThreshold = 10;

    /// <summary>每次触发对所有敌人造成的伤害。</summary>
    private const decimal DamagePerTrigger = 10m;

    private int _hpLost;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override bool ShowCounter => true;

    /// <summary>图标数字 = 已累计的生命损失（照音叉的"还差多少"顺数显示）。</summary>
    public override int DisplayAmount => HpLost;

    /// <summary>跨战斗/跨存档的累计（余数）。必须是属性 + 白名单类型（int）。</summary>
    [SavedProperty]
    public int HpLost
    {
        get => _hpLost;
        private set
        {
            AssertMutable();
            if (_hpLost == value) return;

            _hpLost = value;
            // 差 1 点触发时给图标打金星（照音叉）。
            Status = value == HpLossThreshold - 1 ? RelicStatus.Active : RelicStatus.Normal;
            InvokeDisplayAmountChanged();
        }
    }

    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        try
        {
            if (Owner is not { } owner || creature != owner.Creature) return;
            if (delta >= 0) return;
            if (!CombatManager.Instance.IsInProgress) return;

            HpLost += (int)(-delta);

            int triggers = HpLost / HpLossThreshold;
            if (triggers <= 0) return;

            // 扣掉已结算的整十（余数留到下一场/下一次）。
            HpLost -= triggers * HpLossThreshold;

            if (owner.Creature.CombatState is not { } combatState) return;
            List<Creature> enemies = [.. combatState.HittableEnemies];
            if (enemies.Count == 0) return;

            Flash();
            for (int i = 0; i < triggers; i++)
            {
                await EngineCompat.DamageAsync(new BlockingPlayerChoiceContext(), enemies, DamagePerTrigger, ValueProp.Unpowered, owner.Creature, null, null);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] BattleBanner hp-loss handler failed: {e.Message}");
        }
    }
}
