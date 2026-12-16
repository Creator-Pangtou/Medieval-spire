using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;   // CardType（"来源必须是攻击牌"那道闸）
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 铁钩（Iron Hook）—— 盗贼专属**罕见**遗物。
/// 每场战斗**第一次**造成攻击伤害时，获得与那次伤害**等量**的「赃物」层数。
///
/// ## "第一次"用一次性开关 —— 逐条照本体百年拼图（CentennialPuzzle）
/// 百年拼图是"每场战斗第一次受伤时抽 3 张牌"，本遗物是它的镜像（受伤 → **造成**伤害）：
///  · 普通 bool 字段（**不落存档**——回合/战斗内的临时状态，本体此处也是裸字段）；
///  · 判据链 `CombatManager.Instance.IsInProgress` + `dealer == 自己` + `result.UnblockedDamage &gt; 0`；
///  · `Flash()` 与"置位"紧挨着（**先置位再干效果**：效果里 `await` 之后还可能广播下一段伤害，
///    置位晚了会在多段攻击里连拿几次）；
///  · 清零放 **`AfterCombatEnd`**（下一场战斗自然是全新的一发，不必再去 `BeforeCombatStart` 抢时点）。
///
/// ## "攻击伤害"与"伤害量"的口径照自家剽窃（<see cref="PlagiarizePower"/>），并**多加一道来源闸**
/// 挂在 `AfterDamageGiven`（**不是 Received**）—— 见剽窃的类注释：
/// **致命的那一下不广播 `AfterDamageReceived`**，而"打死的这一下"当然也算造成攻击伤害。
/// 四道本体口径的判据：`dealer` 是自己、`props.IsPoweredAttack()`
/// （= `Move &amp;&amp; !Unpowered`，中毒/灼烧/自伤这类非攻击来源不算）、完整伤害值 &gt; 0
/// （0 伤害的攻击不触发；**被完全格挡的一击照样算数** —— 拳斗的记账里被挡下的部分也是"造成的伤害"），
/// 外加**作者拍板的一道来源闸：必须是「攻击牌」造成的伤害**
/// （`cardSource?.Type == CardType.Attack`）—— **遗物造成的伤害一律不算数**。
/// 理由与依据见方法里 ⑤ 的注释（本体 16 处遗物伤害全标 `Unpowered`，
/// 理论上 `IsPoweredAttack()` 已能挡住；这道闸是把口径写死，与吟游「突强」同一做法）。
///
/// **伤害量照抄本体无色卡「拳斗」（`Fisticuffs`，作者 2026-10-13 指定）** ——
/// 拳斗的原文是"造成伤害。获得等同于**造成的伤害**的格挡"，它的取法：
/// <code>
/// attackCommand.Results.SelectMany(r =&gt; r).Sum(r =&gt; r.TotalDamage + r.OverkillDamage)
/// </code>
/// 也就是 **`TotalDamage`（含被格挡的那部分）+ `OverkillDamage`（过量击杀）= 这一击的完整伤害值**，
/// **不是** `UnblockedDamage`（那个是"敌人实际掉的血"，已扣格挡、不含过量）。
/// 铁钩触发在**单个**伤害事件上，所以不用 Sum 一整个 `AttackCommand.Results`，直接取那一个 `result` 的两个字段相加。
/// ⚠️ 别再退回 `UnblockedDamage`，也别只取 `TotalDamage`（漏掉过量那一截）。
///
/// 赃物加在**自己**身上（它是玩家的战利品计数，战斗结束按层数变金币，见 <see cref="LootPower"/>）；
/// `silent: true` —— 赃物是常驻计数器，别闪"获得状态"的提示。
///
/// ⚠️ 图标按 entry 推导（`iron_hook.png` / `_outline.png` / `big/`），
/// 目前没有图 → 回退原版占位图；出图后用 `arts/make_relic_art.py` 落盘，两棵树都要放。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class IronHook : ThiefRelic
{
    private bool _usedThisCombat;

    /// <summary>
    /// 击杀致胜那一下"没来得及挂进 power"的赃物层数（见 AfterDamageGiven ⑦）。
    /// `AfterCombatEnd` 直接把它按 1 层 = 1 金币补进战斗奖励。
    /// </summary>
    private int _pendingLoot;

    /// <summary>罕见：进战利品池按 33% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    /// <summary>描述里提到「赃物」→ 挂 power hover（赃物是可见 power，自带图标与说明）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LootPower>()
    ];

    /// <summary>本场战斗是否已经拿过（一次性开关，战斗结束清零；照百年拼图的写法）。</summary>
    private bool UsedThisCombat
    {
        get => _usedThisCombat;
        set
        {
            if (_usedThisCombat == value) return;
            AssertMutable();
            _usedThisCombat = value;
        }
    }

    public override async Task AfterDamageGiven(
        PlayerChoiceContext choiceContext,
        Creature? dealer,
        DamageResult result,
        ValueProp props,
        Creature target,
        CardModel? cardSource)
    {
        //① 本场已经拿过 → 直接走（最便宜的判据放最前）。
        if (UsedThisCombat) return;

        //② 整场广播：只看**自己造成的**伤害（遗物的 Owner 是 Player，双方都指向同一个玩家）。
        if (dealer != Owner.Creature) return;

        //③ 百年拼图同款：战斗进行中才算（过图/结算阶段的伤害不作数）。
        if (!CombatManager.Instance.IsInProgress) return;

        //④ "攻击伤害"口径（= Move && !Unpowered）——同剽窃/腐蚀附魔那批。
        if (!props.IsPoweredAttack()) return;

        //⑤ ⚠️ 用户口径：**必须是攻击牌造成的伤害**，遗物/能力/药水造成的伤害一律不算数。
        //   `IsPoweredAttack()` 只看 ValueProp，理论上足够（本体的遗物伤害 16 处**逐条核对**过，
        //   全部标了 `Unpowered`；本模组的乐谱等同样），但那道闸写在属性里、不够显眼 ——
        //   再补一道"来源必须是攻击牌"（与吟游「突强」SforzandoPower 同一做法）：
        //     · 遗物造成的伤害：`cardSource` 恒为 null（本体 16 处遗物伤害都是这么调的）；
        //     · 能力/工具（Power 型）造成的伤害：`Type != Attack`；
        //     · （敌方的 Move 伤害早就被上面的 dealer 判据挡掉了）。
        if (cardSource is null) return;
        if (cardSource.Type != CardType.Attack) return;

        //⑥ 伤害量照抄拳斗（Fisticuffs）：**完整伤害值** = TotalDamage（含被格挡的）+ OverkillDamage（过量击杀）。
        //   ⚠️ 不是 UnblockedDamage（那是"实际掉的血"）。被完全格挡的一击**照样算数**——
        //   拳斗的口径里，被挡下的那部分也是"造成的伤害"；只有总伤害为 0 的攻击（伤害被减到 0）不触发。
        int damage = result.TotalDamage + result.OverkillDamage;
        if (damage <= 0) return;

        Flash();

        //⚠️ 先置位再 await：多段攻击/群体攻击会在同一个钩子里再叫几次，
        //置位晚了会连拿好几份赃物（百年拼图也是这个顺序）。
        UsedThisCombat = true;

        //等量层数 = 上面那个"完整伤害值"（拳斗口径：含被格挡的 + 过量击杀）。
        LootPower? loot = await PowerCmd.Apply<LootPower>(choiceContext, Owner.Creature,
            damage, Owner.Creature, null, silent: true);

        //⑦ 击杀致胜的那一下：`CombatManager.IsEnding` 已经为真（最后一只主敌已死），
        //   而 `PowerCmd.Apply` 开头就写着 `if (IsEnding) return null;` —— power 挂不上，
        //   赃物会**静默丢失**（2026-10-20 作者报"一张牌打死敌人，这次铁钩不赚金币"）。
        //   收起层数记在遗物上，`AfterCombatEnd` 直接补进战斗奖励（口径同 LootPower：每层 1 金币）。
        //   ⚠️ 只在返回 null 时记 —— 正常情况下 power 是可见计数器，不能被记两遍。
        if (loot is null) _pendingLoot += damage;
    }

    /// <summary>战斗结束清零 —— 下一场战斗自然是全新的一发（百年拼图同款）。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        //击杀致胜那一下没收进 power 的赃物（见 AfterDamageGiven ⑦）：直接按 1 层 = 1 金币补进奖励。
        //ⓘ 这个钩子与 LootPower.AfterCombatEnd 是同一窗口（power 尚未被移除、奖励界面尚未生成），
        //   所以补在这里同样来得及、也会进存档。
        if (_pendingLoot > 0)
        {
            try
            {
                room.AddExtraReward(Owner, new GoldReward(_pendingLoot, Owner));
            }
            catch (Exception e)
            {
                //奖励补发失败绝不能拖垮战斗结束流程。
                Godot.GD.PushError($"[StS2Mod] 铁钩：补发赃物奖励失败: {e}");
            }
            _pendingLoot = 0;
        }

        UsedThisCombat = false;
        return Task.CompletedTask;
    }
}
