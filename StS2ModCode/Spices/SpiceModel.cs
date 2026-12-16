using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization; // LocString
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香料轻量模型。直接继承 AbstractModel：开机由游戏模型目录自动收录并建 canonical（category=SPICE），
/// 不参与任何掉落/奖励池。带 CustomID 的具象子类 entry 固定为 CustomID 原文（不加模组前缀），
/// 与 spices.json 的键保持一致。
///
/// 纪律（务必遵守）：
/// - 绝不能 new 子类（游戏会抛 DuplicateModelException）；引用一律走
///   ModelDb.GetId&lt;T&gt;() / ModelDb.GetByIdOrNull&lt;T&gt;(id)。
/// - 效果数值唯一来源在本类子类：触发（ApplyCombatStart）与描述行文（GetEffectText）
///   必须调用同一个"按档位查数值"入口，禁止香囊或行文侧再写一份数值。
/// </summary>
public abstract class SpiceModel : AbstractModel
{
    /// <summary>AbstractModel 唯一抽象成员：香料不接收任何战斗钩子（触发由香囊代发）。</summary>
    public override bool ShouldReceiveCombatHooks => false;

    /// <summary>是否 Boss 香料（同一香囊最多装一件；Boss 掉落类=真）。</summary>
    public virtual bool IsBossSpice => false;

    /// <summary>本香料标题在 "spices" 表的键（如 "healing_herb.title"）。</summary>
    public abstract string TitleLocKey { get; }

    /// <summary>该档位香囊是否支持本香料（不支持的档位触发与行文都跳过）。</summary>
    public abstract bool AppliesToGrade(SachetGrade grade);

    /// <summary>
    /// 行文：本香料在该档位下的"效果句"（已本地化并完成占位替换，句末带句号）。
    /// 与 ApplyCombatStart 共用同一数值查询入口。无效果返回空串。
    /// </summary>
    public abstract string GetEffectText(SachetGrade grade);

    /// <summary>
    /// 触发：香囊 BeforeCombatStart 按槽位逐个 await 调用。效果数值从档位表取（与行文同源）。
    /// </summary>
    public abstract Task ApplyCombatStart(Player player, SachetGrade grade);

    // ============ M3 三形态能力入口（null = 该档位无此形态；数值查询唯一来源在子类静态表） ============

    /// <summary>形态一：开战即时施加 power。</summary>
    public virtual InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) => null;

    /// <summary>形态一（非 power）：开战即时获得格挡。</summary>
    public virtual InstantGainBlockEffect? GetCombatStartBlockEffect(SachetGrade grade) => null;

    /// <summary>形态二：第 N 回合开始触发一次（TurnEffect；用 Power 类需 PowerId）。</summary>
    public virtual TurnEffect? GetTurnEffect(SachetGrade grade) => null;

    /// <summary>形态三：战斗胜利后（当前=金币）。</summary>
    public virtual PostCombatEffect? GetPostCombatEffect(SachetGrade grade) => null;

    /// <summary>形态四门控：是否要求"每场第一张攻击牌伤害 ×2"（灵魂之眼）。</summary>
    public virtual bool WantsFirstAttackDouble(SachetGrade grade) => false;

    /// <summary>形态五门控：是否要求"每场第 3 张能力牌额外重放一次"（灵质）。</summary>
    public virtual bool WantsThirdPowerReplay(SachetGrade grade) => false;

    // ============ 第二批（2026-12-03）：持续触发与生命周期描述符 ============

    /// <summary>开战即时伤害（随机敌人）。</summary>
    public virtual InstantDamageEffect? GetCombatStartDamageEffect(SachetGrade grade) => null;

    /// <summary>开战即时永久提高最大生命。</summary>
    public virtual InstantGainMaxHpEffect? GetCombatStartMaxHpEffect(SachetGrade grade) => null;

    /// <summary>自己每回合开始时重复触发。</summary>
    public virtual RecurringTurnEffect? GetRecurringTurnEffect(SachetGrade grade) => null;

    /// <summary>每打出一张技能牌触发。</summary>
    public virtual SkillPlayedEffect? GetSkillPlayedEffect(SachetGrade grade) => null;

    /// <summary>每抽到一张状态牌触发。</summary>
    public virtual StatusDrawEffect? GetStatusDrawEffect(SachetGrade grade) => null;

    /// <summary>每场战斗第一回合触发。</summary>
    public virtual FirstTurnEffect? GetFirstTurnEffect(SachetGrade grade) => null;

    /// <summary>满足条件的敌人死亡时触发。</summary>
    public virtual EnemyDeathEffect? GetEnemyDeathEffect(SachetGrade grade) => null;

    /// <summary>复制装备栏右侧相邻一格药材的效果（千足虫浆液）。</summary>
    public virtual bool CopiesRightSlot(SachetGrade grade) => false;

    /// <summary>战斗结束后从收藏/装备中消失（消耗型药材）。</summary>
    public virtual bool DisappearsAfterCombat(SachetGrade grade) => false;

    /// <summary>战斗结束后提供一次原生「移除卡牌」奖励。</summary>
    public virtual bool WantsCardRemovalAfterCombat(SachetGrade grade) => false;

    /// <summary>战斗胜利累计 N 场后变化为另一药材。</summary>
    public virtual TransformAfterCombatEffect? GetTransformAfterCombat(SachetGrade grade) => null;

    // ============ 图标（images/spices/<entry>.png，缺图返回 null 由调用方回退） ============

    /// <summary>香料图标 res 路径（entry 小写=CustomID 原文）。</summary>
    public static string IconPathFor(ModelId id) =>
        $"{MainFile.ResPath}/images/spices/{id.Entry.ToLowerInvariant()}.png";

    /// <summary>
    /// 加载香料图标。注意：不做长生命周期静态缓存——场景切换时 Godot 可能释放已导入资源，
    /// 跨场景悬挂引用会导致 ObjectDisposedException（曾致 Rebuild 中断、界面假性"空收藏"）。
    /// 每次现查现载（引擎自带资源缓存），异常一律返回 null。
    /// </summary>
    public static Texture2D? TryLoadIcon(ModelId id)
    {
        try
        {
            string path = IconPathFor(id);
            return ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
        }
        catch (Exception e)
        {
            GD.PushWarning($"[StS2Mod] 香料图标加载失败 {id}: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// 效果文本辅助：查 spices 表 effectKey 模板并注入 {amount}/{turn} 等变量后返回渲染文本。
    /// 模板须带 "#" 前缀以启用 BaseLib SimpleLoc 关键词转换（与治愈草同规约）。
    /// </summary>
    protected static string RenderEffectText(string effectKey, decimal amount, int turn = 0)
    {
        LocString text = new("spices", effectKey);
        if (!text.Exists())
            return "";
        text.Add("amount", amount);
        if (turn > 0)
            text.Add("turn", (decimal)turn);
        return text.GetFormattedText();
    }
}
