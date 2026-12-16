using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 工具袋（Tool Bag）—— 盗贼专属**罕见**遗物。
/// 每打出 7 张牌，将 1 张随机**普通工具**加入手牌。计数**跨战斗保留**。
///
/// ## 计数与徽标：逐条照本体音叉（TuningFork）
/// 三条一起抄，缺一条手感就不对：
///  ① **[SavedProperty] 累计值扣减不清零** —— 每满 7 扣 7、**余数继续累计**
///     （`-= CardsPerTrigger`，不是归零）；跨战斗保留（音叉亦是如此）；
///  ② **顶栏徽标显示当前进度**：`ShowCounter => true` + `DisplayAmount`，每次改动都要
///     `InvokeDisplayAmountChanged()`（引擎不会自己发现数值变了）；
///  ③ **蓄满的两种视觉**：进度到"还差 1 张"时图标点亮（`Status = RelicStatus.Active`）；
///     触发瞬间 `IsActivating = true` → 徽标短暂抬到**满值 7** + `Flash()`，1 秒后落回 ——
///     即音叉的 `DoActivateVisuals`。
///     ⚠️ 唯一的加固：尾声用 try/finally 包住（音叉没有）。`Flash`/`Cmd.Wait` 一旦抛异常，
///     `IsActivating` 会永久卡在 true → 徽标一辈子显示 7、进度再也看不见，不值得赌。
/// 计数钩子也照音叉：**打完牌（`AfterCardPlayed`）才计**，自动打出（回声/乐曲那类）同样算；
/// 音叉没有"每次战斗重计"，本遗物也没有（描述里没写"每场战斗"，是**整局累计**）。
///
/// ## 发牌复用「应有尽有」那条路
/// `ThiefTool.CreateRandomToolInHand(Owner, combatState, CardRarity.Common)` —— 档次筛的是
/// <see cref="ThiefTool.ToolRarity"/>（引擎眼里工具恒为 `CardRarity.Token`，见 ThiefTool 的类注释），
/// 命中**袖箭 / 烟雾弹 / 灌铅骰子**这三件普通工具；掷骰走
/// `RunState.Rng.CombatCardGeneration` 的加权轮盘（多人 lockstep 两端一致 ✓），
/// 入牌堆走 `AddGeneratedCardToCombat`（直造、不经任何随机生成过滤器）。
///
/// ⚠️ 打出的**工具本身也算数**（描述写的是"每打出 7 张牌"，没有排除工具）——
/// 与「应有尽有」的"非工具牌"判据刻意不同，别照抄那一份。
///
/// ⚠️ 图标按 entry 推导（`tool_bag.png` / `tool_bag_outline.png` / `big/tool_bag.png`），
/// 目前没有图 → 回退原版占位图；出图后用 `arts/make_relic_art.py` 落盘，两棵树都要放。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class ToolBag : ThiefRelic
{
    /// <summary>触发阈值：每打出这么多张牌发一件工具（设计稿写死 7）。</summary>
    private const int CardsPerTrigger = 7;

    private bool _isActivating;
    private int _cardsPlayed;

    /// <summary>罕见：进战利品池按 25% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    /// <summary>顶栏显示计数徽标（平时是当前进度 0~6）。</summary>
    public override bool ShowCounter => true;

    /// <summary>
    /// 徽标数值：平时是当前进度（0~6）；触发那一瞬间抬到满值（7）—— 照音叉的 `DisplayAmount`。
    /// 满值从 <see cref="CanonicalVars"/> 的 `CardsVar` 取（音叉取的也是 `DynamicVars.Cards`）。
    /// </summary>
    public override int DisplayAmount => IsActivating ? DynamicVars.Cards.IntValue : StS2Mod_ToolBagCardsPlayed;

    /// <summary>描述里的 `{Cards}`（同时供上面 DisplayAmount 取"满值"）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(CardsPerTrigger)
    ];

    /// <summary>描述里提到「工具」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    /// <summary>
    /// 跨战斗保留的计数。两个硬约束照「注射器」的踩坑记录：
    ///  ① 必须是**属性**（引擎只枚举 `GetProperties()`，打在字段上的标记永远不保存）；
    ///  ② 类型必须在白名单里（**int** ✓；decimal ✗ 会在存档时抛 JsonException → 过图永久黑屏）。
    /// 属性名带 mod 前缀 + 遗物名（防与别的遗物撞键，同「乐谱」的 `StS2Mod_MelodyPlayed`）。
    /// </summary>
    [SavedProperty]
    public int StS2Mod_ToolBagCardsPlayed
    {
        get => _cardsPlayed;
        set
        {
            AssertMutable();
            if (_cardsPlayed == value) return;   //音叉同款：值没变就不刷 UI
            _cardsPlayed = value;
            UpdateDisplay();
        }
    }

    /// <summary>"正在触发"的瞬时状态（不存档）：徽标此时显示满值。</summary>
    private bool IsActivating
    {
        get => _isActivating;
        set
        {
            AssertMutable();
            if (_isActivating == value) return;
            _isActivating = value;
            UpdateDisplay();
        }
    }

    /// <summary>
    /// 刷新徽标与图标状态 —— 逐字照音叉的 `UpdateDisplay`：
    /// 「还差 1 张」（进度 = 阈值 - 1）时把图标点亮（<see cref="RelicStatus.Active"/>），
    /// 其余时刻都是 Normal；最后一行的通知不能省，否则数字不刷新。
    /// </summary>
    private void UpdateDisplay()
    {
        Status = !_isActivating && _cardsPlayed == CardsPerTrigger - 1
            ? RelicStatus.Active
            : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只统计自己打出的牌（遗物 Owner 是 Player，战斗里卡牌的 Owner 也是 Player）。
        if (cardPlay?.Card is not { } card) return;
        if (card.Owner != Owner) return;

        StS2Mod_ToolBagCardsPlayed++;
        if (StS2Mod_ToolBagCardsPlayed < CardsPerTrigger) return;

        //触发过程可能撞上"最后一个敌人被打死 → 过图结算"这类零容错区：
        //异常一律吞掉并记日志，绝不能让它把过图流程炸掉（同乐谱/注射器的兜底范式）。
        try
        {
            //音叉的顺序：先起视觉（不挡结算），收益立刻跟上。
            //（显式 `_ =` 丢弃：`RunSafely` 返回 Task、只在后台替我们记异常，
            //  在 async 方法里裸调会被 CS4014 点名。同款写法在全同步的事件回调里不带这条警告。）
            _ = TaskHelper.RunSafely(DoActivateVisuals());

            if (Owner.Creature?.CombatState is { } combatState)
            {
                await ThiefTool.CreateRandomToolInHand(Owner, combatState, CardRarity.Common);
            }
        }
        catch (System.Exception e)
        {
            Godot.GD.PushError($"[StS2Mod] 工具袋触发异常（已吞掉，避免影响过图/结算）: {e}");
        }

        //余数保留（音叉同款：扣掉一个阈值，而不是清零）——放 try 外面，
        //保证即使发牌失败也不会"每打一张都重试触发"。
        StS2Mod_ToolBagCardsPlayed -= CardsPerTrigger;
    }

    /// <summary>
    /// 触发瞬间的视觉：徽标抬到满值 + 遗物闪光，1 秒后落回。
    /// ⚠️ 尾声用 try/finally（音叉没有，见类注释 ③）——异常也不能让 `IsActivating` 卡在 true。
    /// 走的是本地 SceneTreeTimer，不影响多人确定性（同 CardPileFx 的说明）。
    /// </summary>
    private async Task DoActivateVisuals()
    {
        IsActivating = true;
        try
        {
            Flash();
            await Cmd.Wait(1f);
        }
        finally
        {
            IsActivating = false;
        }
    }
}
