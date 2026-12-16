using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Character;
using StS2Mod.ScholarCode.Keywords;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 象牙梳（Ivory Comb）——学者专属**罕见**遗物：
/// **每触发 4 次守藏，获得 4 点格挡**（进度照本体「双节棍」Nunchaku 的顶栏徽标；
/// 计数用 <c>[SavedProperty]</c> **跨战斗保留**）。
///
/// 计数口径 = 一张牌**每触发一次守藏**记 1 次：
///   · 主动（擦亮 / 展览 / 保养藏书）走 <see cref="Utils.HoardEffects.TriggerAsync"/>，一次调用记 1 次；
///   · 被动（回合末被保留）走 <see cref="Cards.ScholarCard.BeforeFlush"/>；
///   · 只带「呵护」标记的牌（含非学者牌）由 <see cref="Powers.CareHoardPower.BeforeFlush"/> 补记——
///     同时带学者守藏和呵护标记的牌在被动路径上两个钩子都会跑，
///     靠 CareHoardPower 跳过「是 ScholarCard 且自带守藏」的牌去重，只记 1 次。
///
/// [SavedProperty] 两条硬约束（见 Syringe/SheetMusic 的踩坑记录）：
///   ① 必须是**属性**（引擎只枚举 GetProperties）；② 类型在引擎白名单里（**int** ✓，decimal ✗）；
///   ③ 属性名带 <c>StS2Mod_</c> 前缀防多模组串档。
///
/// 格挡走 `ValueProp.Unpowered`（本体遗物给格挡的口径：**不吃敏捷**，也不触发"升级技能牌加格挡"类加成）。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class IvoryComb : ScholarRelic
{
    /// <summary>触发阈值：每这么多次守藏触发一次。</summary>
    private const int TriggersPerBlock = 4;

    /// <summary>当前进度（每满 4 次扣 4、余数继续累计）。</summary>
    private int _triggers;

    public override RelicRarity Rarity => RelicRarity.Uncommon;

    /// <summary>顶栏显示计数徽标（当前进度 0~3）。</summary>
    public override bool ShowCounter => true;

    /// <summary>徽标数值 = 当前已累计的触发次数。</summary>
    public override int DisplayAmount => _triggers;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new BlockVar(4m, ValueProp.Unpowered)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ScholarKeywords.Hoard),
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    /// <summary>跨战斗保留的守藏触发次数（必须是属性、int、带前缀，见类注释）。</summary>
    [SavedProperty]
    private int StS2Mod_HoardTriggers
    {
        get => _triggers;
        set
        {
            AssertMutable();
            _triggers = value;
            InvokeDisplayAmountChanged();
        }
    }

    /// <summary>由 <see cref="Utils.HoardEffects.NotifyHoardTriggered"/> 调用：发生了一次守藏触发。</summary>
    internal async Task OnHoardTriggered(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;
        if (owner.Creature.CombatState is null) return;

        //触发可能在回合末弃牌/过图结算的零容错窗口里：异常一律吞掉并记日志（同 SheetMusic）。
        try
        {
            StS2Mod_HoardTriggers = _triggers + 1;

            while (_triggers >= TriggersPerBlock)
            {
                StS2Mod_HoardTriggers = _triggers - TriggersPerBlock;
                Flash();
                await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, null);
            }
        }
        catch (System.Exception e)
        {
            Godot.GD.PushError($"[ScholarMod] 象牙梳触发异常（已吞掉，避免影响结算）: {e}");
        }
    }
}
