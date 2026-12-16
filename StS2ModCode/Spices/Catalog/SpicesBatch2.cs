using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;           // EnergyIconHelper
using MegaCrit.Sts2.Core.Localization;      // LocString
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Character;         // PlagueDoctorCardPool

namespace StS2Mod.StS2ModCode.Spices.Catalog;

// ============================================================================================
// 药材第二批（2026-12-03，16 种 + 闪光果核变体）。
// 数值唯一来源 = 各类的 GetEffectText / Get*Effect；触发统一由 SachetRelic 分发。
// loc 键 = CustomID 原文 + ".title/.effect"（spices 表，effect 带 # 前缀启用关键词转换）。
// ============================================================================================

/// <summary>多尼斯异鸟喙（多尼斯异鸟 BYRDONIS，精英）——战斗开始时对随机敌人造成 18 点伤害。</summary>
[CustomID("byrdonis_beak")]
public sealed class ByrdonisBeakSpice : SpiceModel
{
    public const string TitleKey = "byrdonis_beak.title";
    public const string EffectKey = "byrdonis_beak.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 18m);
    public override InstantDamageEffect? GetCombatStartDamageEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, 18m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>旧日镰刃（旧日雕像 BYGONE_EFFIGY，精英）——第三回合开始时获得 3 点力量。</summary>
[CustomID("effigy_scythe")]
public sealed class EffigyScytheSpice : SpiceModel
{
    public const string TitleKey = "effigy_scythe.title";
    public const string EffectKey = "effigy_scythe.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 3m, 3);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(3, TurnEffectKind.Power, SpiceEffectTarget.Self, ModelDb.GetId<StrengthPower>(), 3m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>寄生虫（异蛙寄生虫 PHROG_PARASITE，精英）——≥10 层疫病的非爪牙敌人死亡时回复 3 点生命。</summary>
[CustomID("phrog_parasite")]
public sealed class PhrogParasiteSpice : SpiceModel
{
    public const string TitleKey = "phrog_parasite.title";
    public const string EffectKey = "phrog_parasite.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 3m);
    public override EnemyDeathEffect? GetEnemyDeathEffect(SachetGrade grade) => new(3m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>被污染的珊瑚（鬼祟珊瑚群 SKULKING_COLONY，精英）——每回合开始时获得 8 层硬化外壳。</summary>
[CustomID("polluted_coral")]
public sealed class PollutedCoralSpice : SpiceModel
{
    public const string TitleKey = "polluted_coral.title";
    public const string EffectKey = "polluted_coral.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 8m);
    public override RecurringTurnEffect? GetRecurringTurnEffect(SachetGrade grade) =>
        new(RecurringTurnKind.PowerSelf, ModelDb.GetId<HardenedShellPower>(), 8m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>花园鳍（花园幽灵鳗 PHANTASMAL_GARDENER，精英）——回合开始时每个攻击意图敌人给 3 格挡。</summary>
[CustomID("garden_fin")]
public sealed class GardenFinSpice : SpiceModel
{
    public const string TitleKey = "garden_fin.title";
    public const string EffectKey = "garden_fin.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 3m);
    public override RecurringTurnEffect? GetRecurringTurnEffect(SachetGrade grade) =>
        new(RecurringTurnKind.BlockPerAttackingEnemy, null, 3m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>骇鳗眼（骇鳗 TERROR_EEL，精英）——战斗开始时给予随机敌人 25 层尖叫。</summary>
[CustomID("terror_eel_eye")]
public sealed class TerrorEelEyeSpice : SpiceModel
{
    public const string TitleKey = "terror_eel_eye.title";
    public const string EffectKey = "terror_eel_eye.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 25m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<ShriekPower>(), 25m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>感染四面体（感染棱柱 INFESTED_PRISM，精英）——每打出一张技能牌，随机敌人获得 2 层污染。</summary>
[CustomID("infected_tetrahedron")]
public sealed class InfectedTetrahedronSpice : SpiceModel
{
    public const string TitleKey = "infected_tetrahedron.title";
    public const string EffectKey = "infected_tetrahedron.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override SkillPlayedEffect? GetSkillPlayedEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<TaintedPower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>蜂巢（蜂群术士 ENTOMANCER，精英）——每抽到状态牌，获得 1 格挡并为其添加虚无。</summary>
[CustomID("hive")]
public sealed class HiveSpice : SpiceModel
{
    public const string TitleKey = "hive.title";
    public const string EffectKey = "hive.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m);
    public override StatusDrawEffect? GetStatusDrawEffect(SachetGrade grade) => new(1m, true);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>千足虫浆液（残杀千足虫 DECIMILLIPEDE_ELITE，遭遇）——复制右侧相邻药材的效果。</summary>
[CustomID("millipede_slime")]
public sealed class MillipedeSlimeSpice : SpiceModel
{
    public const string TitleKey = "millipede_slime.title";
    public const string EffectKey = "millipede_slime.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 0m);
    public override bool CopiesRightSlot(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>草蜢翅膀（偷窃草蜢 THIEVING_HOPPER，普通）——战斗开始时给予随机敌人 5 层振翅。</summary>
[CustomID("hopper_wing")]
public sealed class HopperWingSpice : SpiceModel
{
    public const string TitleKey = "hopper_wing.title";
    public const string EffectKey = "hopper_wing.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 5m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<FlutterPower>(), 5m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>淤泥螺壳（淤泥旋螺 SLUDGE_SPINNER，普通）——战斗开始时给予所有单位 1 层虚弱。</summary>
[CustomID("silt_shell")]
public sealed class SiltShellSpice : SpiceModel
{
    public const string TitleKey = "silt_shell.title";
    public const string EffectKey = "silt_shell.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.AllCreatures, ModelDb.GetId<WeakPower>(), 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>史莱姆粘液（史莱姆遭遇 SLIMES_NORMAL / SLIMES_WEAK）——第一回合 1 能量 + 1 张黏液入抽牌堆。</summary>
[CustomID("slime_goo")]
public sealed class SlimeGooSpice : SpiceModel
{
    public const string TitleKey = "slime_goo.title";
    public const string EffectKey = "slime_goo.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;

    public override string GetEffectText(SachetGrade grade)
    {
        //文本里的 [E] 会被 BaseLib SimpleLoc 展开成 {energyPrefix:energyIcons(1)}，
        //必须补上引擎在 CardModel.GetDescriptionForPile 里才会注入的 energyPrefix，
        //否则整个字符串的占位符都不展开（会直接显示 {amount} / {energyPrefix:...}）。
        LocString text = new("spices", EffectKey);
        if (!text.Exists())
            return "";
        text.Add("amount", 1m);
        text.Add("energyPrefix", EnergyIconHelper.GetPrefix(ModelDb.CardPool<PlagueDoctorCardPool>()));
        return text.GetFormattedText();
    }

    public override FirstTurnEffect? GetFirstTurnEffect(SachetGrade grade) => new(1m, 1);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>蛮兽尾（蛮兽 MAWLER，普通）——开战 +2 最大生命（永久）与 1 层再生；战后消失。</summary>
[CustomID("mawler_tail")]
public sealed class MawlerTailSpice : SpiceModel
{
    public const string TitleKey = "mawler_tail.title";
    public const string EffectKey = "mawler_tail.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantGainMaxHpEffect? GetCombatStartMaxHpEffect(SachetGrade grade) => new(2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<RegenPower>(), 1m);
    public override bool DisappearsAfterCombat(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>罐装活雾（活雾 LIVING_FOG，普通）——开战 2 层烟雾弥漫；战后删牌；战后消失。</summary>
[CustomID("canned_fog")]
public sealed class CannedFogSpice : SpiceModel
{
    public const string TitleKey = "canned_fog.title";
    public const string EffectKey = "canned_fog.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<SmoggyPower>(), 2m);
    public override bool WantsCardRemovalAfterCombat(SachetGrade grade) => true;
    public override bool DisappearsAfterCombat(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>闪光果（闪光贾克斯果 SNAPPING_JAXFRUIT，普通）——开战 2 层再生；2 场战斗后变化为闪光果核。</summary>
[CustomID("flash_fruit")]
public sealed class FlashFruitSpice : SpiceModel
{
    public const string TitleKey = "flash_fruit.title";
    public const string EffectKey = "flash_fruit.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<RegenPower>(), 2m);
    public override TransformAfterCombatEffect? GetTransformAfterCombat(SachetGrade grade) =>
        new(ModelDb.GetId<FlashFruitCoreSpice>(), 2);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>闪光果核（由闪光果变化而来）——战斗开始时所有敌人获得 1 点力量。</summary>
[CustomID("flash_fruit_core")]
public sealed class FlashFruitCoreSpice : SpiceModel
{
    public const string TitleKey = "flash_fruit_core.title";
    public const string EffectKey = "flash_fruit_core.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.AllEnemies, ModelDb.GetId<StrengthPower>(), 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>黄金藤壶（幽灵船 HAUNTED_SHIP，普通）——战后额外 100 金币；战后消失。</summary>
[CustomID("golden_barnacle")]
public sealed class GoldenBarnacleSpice : SpiceModel
{
    public const string TitleKey = "golden_barnacle.title";
    public const string EffectKey = "golden_barnacle.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 100m);
    public override PostCombatEffect? GetPostCombatEffect(SachetGrade grade) => new(100m);
    public override bool DisappearsAfterCombat(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}
