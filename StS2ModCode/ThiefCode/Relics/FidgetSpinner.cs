using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 指尖陀螺（Fidget Spinner）—— 盗贼专属**稀有**遗物。
/// 你每在同一回合内打出 3 张「工具」牌，就获得 1 点「技巧」。
///
/// ## 做法逐条照本体手里剑（Shuriken）/ 苦无（Kunai）
/// 这两件除"给的 power 不同"外**逐行同构**（吃的是攻击牌 → 力量 / 敏捷），
/// 本遗物把判据换成"带「工具」关键词的牌"、收益换成技巧，其余一字不差：
///  ① **顶栏徽标**：`ShowCounter => CombatManager.Instance.IsInProgress` —— 计数只在战斗里有意义
///     （出战斗立刻不显示，与手里剑一致）；
///  ② **显示值取模**：`ToolsPlayedThisTurn % 3` → 值域恒 0~2；触发那一瞬间（`IsActivating`）
///     抬到满值 3，`Flash()` 后 1 秒落回 —— 手里剑的 `DisplayAmount` + `DoActivateVisuals`；
///  ③ **图标点亮**：进度 = 阈值 - 1（即 2/3）时 `RelicStatus.Active`；
///  ④ **清零时机**：`BeforeSideTurnStart` 且 `participants.Contains(Owner.Creature)`
///     —— **只在自己这边回合开始时清**（敌方回合开始不能抹掉本回合进度，同手鼓/彩虹戒指的写法）；
///     战斗结束再清一次（`AfterCombatEnd`），免得残余数字带到下一场；
///  ⑤ **触发计数不清零**（手里剑同款）：一回合打 6 张工具 = 拿 2 点技巧，
///     显示靠 ② 的取模自动归位 —— 别改成"触发后清零"。
///
/// ## 「工具」判据
/// `card.Keywords.Contains(ThiefKeywords.Tool)` —— 与「应有尽有」同一条判据
/// （关键词挂在 <see cref="Cards.ThiefTool"/> 基类上，新做的工具自动带上；
/// 引擎眼里它们的稀有度恒为 Token，见工具基类注释）。
/// **只认自己打出的牌**（`card.Owner != Owner` 直接跳过），多人的对手打工具不给你加。
///
/// ⚠️ 图标按 entry 推导（`fidget_spinner.png` / `_outline.png` / `big/`），
/// 目前没有图 → 回退原版占位图；出图后用 `arts/make_relic_art.py` 落盘，两棵树都要放。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class FidgetSpinner : ThiefRelic
{
    /// <summary>触发阈值：同一回合内打出这么多张工具牌触发一次（设计稿写死 3）。</summary>
    private const int ToolsPerTrigger = 3;

    private bool _isActivating;
    private int _toolsPlayedThisTurn;

    /// <summary>稀有：进战利品池按 17% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>顶栏显示计数徽标 —— 手里剑同款：**只在战斗进行中显示**。</summary>
    public override bool ShowCounter => CombatManager.Instance.IsInProgress;

    /// <summary>
    /// 徽标数值：平时是本回合已打出的工具数**取模**（0~2）；触发那一瞬间抬到满值（3）。
    /// 取模与手里剑一致 —— 触发后计数器并不清零，靠取模显示"距离下一次还差几张"。
    /// </summary>
    public override int DisplayAmount => IsActivating
        ? DynamicVars.Cards.IntValue
        : ToolsPlayedThisTurn % DynamicVars.Cards.IntValue;

    /// <summary>描述里的 `[blue]{Cards}[/blue]` 与 `[blue]{FinessePower}[/blue]`。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(ToolsPerTrigger),
        new PowerVar<FinessePower>(1m)
    ];

    /// <summary>描述里提到「工具」与「技巧」→ 两条 hover 都挂（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool),
        HoverTipFactory.FromPower<FinessePower>()
    ];

    /// <summary>"正在触发"的瞬时状态（不清档）：徽标此时显示满值。</summary>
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

    /// <summary>本回合已打出的工具数（回合内临时状态，不落存档 —— 手里剑/苦无同样如此）。</summary>
    private int ToolsPlayedThisTurn
    {
        get => _toolsPlayedThisTurn;
        set
        {
            AssertMutable();
            if (_toolsPlayedThisTurn == value) return;
            _toolsPlayedThisTurn = value;
            UpdateDisplay();
        }
    }

    /// <summary>
    /// 刷新徽标与图标状态 —— 逐字照手里剑的 `UpdateDisplay`：
    /// 「还差 1 张」（进度 % 阈值 == 阈值 - 1）时把图标点亮（<see cref="RelicStatus.Active"/>），
    /// 其余时刻都是 Normal；最后一行的通知不能省，否则数字不刷新。
    /// </summary>
    private void UpdateDisplay()
    {
        Status = !_isActivating && _toolsPlayedThisTurn % ToolsPerTrigger == ToolsPerTrigger - 1
            ? RelicStatus.Active
            : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }

    /// <summary>自己这边回合开始时把本回合计数清零（手里剑同款 —— 敌方回合开始不清）。</summary>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner.Creature)) return Task.CompletedTask;

        ToolsPlayedThisTurn = 0;
        Status = RelicStatus.Normal;
        return Task.CompletedTask;
    }

    /// <summary>战斗结束再清一次，免得残余数字/点亮状态带到下一场（手里剑同款）。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        Status = RelicStatus.Normal;
        ToolsPlayedThisTurn = 0;
        IsActivating = false;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //① 只统计自己打出的牌（遗物 Owner 是 Player，战斗里卡牌的 Owner 也是 Player）；
        //② 手里剑同款：战斗进行中才计（过图/结算阶段的出牌不算）。
        if (cardPlay?.Card is not { } card) return;
        if (card.Owner != Owner) return;
        if (!CombatManager.Instance.IsInProgress) return;

        //③ 「工具」判据（同「应有尽有」）——工具基类自带该关键词，新工具自动算数。
        if (!card.Keywords.Contains(ThiefKeywords.Tool)) return;

        ToolsPlayedThisTurn++;

        //触发计数**不清零**（手里剑同款）：一回合 6 张工具 = 两次触发，显示由取模归位。
        if (ToolsPlayedThisTurn % ToolsPerTrigger != 0) return;

        //先起视觉（不挡结算），收益立刻跟上 —— 手里剑的顺序。
        //（显式 `_ =` 丢弃：`RunSafely` 返回 Task、只在后台记异常，在 async 方法里裸调会吃 CS4014。）
        _ = TaskHelper.RunSafely(DoActivateVisuals());

        //技巧是可见 power，层数 >0 不会被 Apply 跳过；遗物没有卡牌来源，末参传 null。
        await PowerCmd.Apply<FinessePower>(choiceContext, Owner.Creature,
            DynamicVars["FinessePower"].BaseValue, Owner.Creature, null);
    }

    /// <summary>
    /// 触发瞬间的视觉：徽标抬到满值 + 遗物闪光，1 秒后落回。
    /// ⚠️ 尾声用 try/finally（手里剑没有，是本模组的加固）：异常也不能让 `IsActivating` 卡在 true、
    /// 把徽标永久钉在满值上。走本地 SceneTreeTimer，不影响多人确定性。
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
