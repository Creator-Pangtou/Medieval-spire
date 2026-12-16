using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 圣钉（Holy Nail）——圣骑士专属稀有遗物（Rare）。
/// 每触发 8 次光环效果，抽 1 张牌；计数跨战斗保留。
///
/// 触发口径与「光环余波」完全一致：<see cref="AuraTriggerSignal"/> 只在
/// `TriggerAuraAndNotify` / `GenericAura.Trigger` 的 notifyAsTrigger 分支里发出，
/// 所以回合开始、冲击、神圣新星 / 审判光环、通用光环都算；"打出光环牌结算一次"不算。
///
/// ## 计数/徽标：逐条照本体音叉（TuningFork）
///  · `[SavedProperty]` 计数是**已累计的触发次数**（0~7），徽标**顺数**显示进度（不是倒数）；
///  · 进度到"还差 1 次"（7）时图标点亮（`RelicStatus.Active`）；
///  · 触发瞬间 `IsActivating = true` → 徽标短暂抬到满值 8 + `Flash()`，1 秒后落回，再按阈值扣减（余数继续累计）；
///  · 每次变化都 `InvokeDisplayAmountChanged()`（引擎不会自己发现数值变了）。
/// 计数入口同音叉的 `NotifySkillPlayed`：<see cref="NotifyAuraTriggered"/>。
///
/// ⚠️ 触发派发由 <see cref="AuraTriggerSignal.RaiseAsync"/> 直接找玩家身上的**可变遗物实例**
/// 调用 <see cref="OnAuraTriggeredAsync"/>——**不要**改回构造函数里订阅静态事件：
/// 遗物是 `canonical.ToMutable()` 的克隆，构造函数只对 canonical 跑一次，
/// 可变副本永远收不到事件（圣钉计数一直显示 8 的根因）。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class HolyNail : PaladinRelic
{
    /// <summary>每触发这么多次光环，抽 1 张牌。</summary>
    private const int Threshold = 8;

    private bool _isActivating;
    private int _auraTriggers;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    public override bool ShowCounter => true;

    /// <summary>徽标数值：平时是已累计的触发次数（0~7）；触发瞬间抬到满值 8（照音叉）。</summary>
    public override int DisplayAmount => IsActivating ? Threshold : StS2Mod_HolyNailAuraTriggers;

    /// <summary>"正在触发"的瞬时状态（不存档）：徽标此时显示满值、不点亮。</summary>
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
    /// 跨战斗/跨存档的光环触发计数（0 ~ 7 的余数）。必须是属性 + int（白名单）。
    /// 属性名带 mod 前缀，防与其它模组同名串档（同「乐谱 / 工具袋」）。
    /// </summary>
    [SavedProperty]
    public int StS2Mod_HolyNailAuraTriggers
    {
        get => _auraTriggers;
        private set
        {
            AssertMutable();
            if (_auraTriggers == value) return;
            _auraTriggers = value;
            UpdateDisplay();
        }
    }

    /// <summary>
    /// 计数一次光环触发（照音叉的 `NotifySkillPlayed`）。只记账、不结算；
    /// 结算（抽牌）在 <see cref="OnAuraTriggeredAsync"/> 里按阈值执行。
    /// </summary>
    public void NotifyAuraTriggered()
    {
        StS2Mod_HolyNailAuraTriggers++;
    }

    /// <summary>
    /// 由 <see cref="AuraTriggerSignal.RaiseAsync"/> 在玩家身上找到本遗物的**可变实例**后调用。
    /// 自守护：必须是可变实例、且 Owner 与触发玩家一致（多份遗物/异常路径兜底）。
    /// </summary>
    internal async Task OnAuraTriggeredAsync(PlayerChoiceContext choiceContext, Player player)
    {
        try
        {
            if (!IsMutable) return;
            if (Owner is not { } owner || player != owner) return;

            NotifyAuraTriggered();
            if (StS2Mod_HolyNailAuraTriggers < Threshold) return;

            //照音叉：先点亮满值动画，再结算，最后按阈值扣减（余数继续累计）。
            _ = TaskHelper.RunSafely(DoActivateVisuals());
            await CardPileCmd.Draw(choiceContext, 1m, player);
            StS2Mod_HolyNailAuraTriggers -= Threshold;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] HolyNail aura-trigger handler failed: {e.Message}");
        }
    }

    /// <summary>触发瞬间的视觉（照音叉 `DoActivateVisuals`；try/finally 防徽标卡在满值）。</summary>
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

    /// <summary>刷新徽标与图标状态（照音叉 `UpdateDisplay`）。</summary>
    private void UpdateDisplay()
    {
        Status = !_isActivating && _auraTriggers == Threshold - 1
            ? RelicStatus.Active
            : RelicStatus.Normal;
        InvokeDisplayAmountChanged();
    }
}
