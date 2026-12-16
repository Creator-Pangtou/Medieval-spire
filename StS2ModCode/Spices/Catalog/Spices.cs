using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Powers; // LubricatePower（自研）

namespace StS2Mod.StS2ModCode.Spices.Catalog;
// ============================================================================================
// M3 香料内容表（spice.md，15 种，除治愈草外全部由击杀/遭遇掉落获得）。
// 数值唯一来源 = 各类的静态配置与 GetEffectText；触发统一由 SachetRelic 经 SpiceEffectRunner 分发。
// loc 键 = CustomID 原文 + ".title/.effect"（spices 表，effect 带 # 前缀启用关键词转换）。
// ============================================================================================

/// <summary>墨泥（墨影幻灵 Vantom，Boss）——战斗开始时获得 2 层润滑。</summary>
[CustomID("ink_mud")]
public sealed class InkMudSpice : SpiceModel
{
    public const string TitleKey = "ink_mud.title";
    public const string EffectKey = "ink_mud.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<LubricatePower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>仪式兽角（仪式兽 CeremonialBeast，Boss）——第 2 回合开始时获得 1 层仪式。</summary>
[CustomID("ritual_horn")]
public sealed class RitualHornSpice : SpiceModel
{
    public const string TitleKey = "ritual_horn.title";
    public const string EffectKey = "ritual_horn.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m, 2);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(2, TurnEffectKind.Power, SpiceEffectTarget.Self, ModelDb.GetId<RitualPower>(), 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>枯木（同族小队 TheKinBoss 遭遇，Boss）——战斗开始时给予随机敌人 2 层虚弱。</summary>
[CustomID("kin_rot")]
public sealed class KinRotSpice : SpiceModel
{
    public const string TitleKey = "kin_rot.title";
    public const string EffectKey = "kin_rot.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<WeakPower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>蛇皮（蛇行扼杀者 SlitheringStrangler）——战斗开始时给予随机敌人 3 层紧缠。</summary>
[CustomID("strangler_skin")]
public sealed class StranglerSkinSpice : SpiceModel
{
    public const string TitleKey = "strangler_skin.title";
    public const string EffectKey = "strangler_skin.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 3m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<ConstrictPower>(), 3m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>蝇菌（飞蝇菌子 Flyconid）——战斗开始时给予所有敌人 2 层脆弱。</summary>
[CustomID("flyconid_spore")]
public sealed class FlyconidSporeSpice : SpiceModel
{
    public const string TitleKey = "flyconid_spore.title";
    public const string EffectKey = "flyconid_spore.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.AllEnemies, ModelDb.GetId<FrailPower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>乐加之爪（乐加维林族母 LagavulinMatriarch，Boss）——第 3 回合开始时吸取随机敌人 1 点力敏。</summary>
[CustomID("lagavulin_claw")]
public sealed class LagavulinClawSpice : SpiceModel
{
    public const string TitleKey = "lagavulin_claw.title";
    public const string EffectKey = "lagavulin_claw.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m, 3);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(3, TurnEffectKind.DrainStrengthDexterity, SpiceEffectTarget.RandomEnemy, null, 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>瀑布石苔（瀑布巨兽 WaterfallGiant，Boss）——第 4 回合开始时回复 10 点生命。</summary>
[CustomID("waterfall_moss")]
public sealed class WaterfallMossSpice : SpiceModel
{
    public const string TitleKey = "waterfall_moss.title";
    public const string EffectKey = "waterfall_moss.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 10m, 4);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(4, TurnEffectKind.HealSelf, SpiceEffectTarget.Self, null, 10m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>异鱼内脏（灵魂异鱼 SoulFysh，Boss）——第 4 回合开始时获得 1 层无实体。</summary>
[CustomID("soulfish_innards")]
public sealed class SoulfishInnardsSpice : SpiceModel
{
    public const string TitleKey = "soulfish_innards.title";
    public const string EffectKey = "soulfish_innards.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m, 4);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(4, TurnEffectKind.Power, SpiceEffectTarget.Self, ModelDb.GetId<IntangiblePower>(), 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>污染珍珠（下水道蚌 SewerClam）——战斗开始时获得 3 层覆甲。</summary>
[CustomID("sewer_pearl")]
public sealed class SewerPearlSpice : SpiceModel
{
    public const string TitleKey = "sewer_pearl.title";
    public const string EffectKey = "sewer_pearl.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 3m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<PlatingPower>(), 3m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>小地精角（地精佣兵 GremlinMerc）——战斗结束时额外获得 10 金币。</summary>
[CustomID("gremlin_horn")]
public sealed class GremlinHornSpice : SpiceModel
{
    public const string TitleKey = "gremlin_horn.title";
    public const string EffectKey = "gremlin_horn.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 10m);
    public override PostCombatEffect? GetPostCombatEffect(SachetGrade grade) => new(10m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>火箭钳（帝皇蟹 KaiserCrabBoss 遭遇，Boss）——第 4 回合开始时对所有敌人造成 35 点伤害。</summary>
[CustomID("kaiser_rocket")]
public sealed class KaiserRocketSpice : SpiceModel
{
    public const string TitleKey = "kaiser_rocket.title";
    public const string EffectKey = "kaiser_rocket.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 35m, 4);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(4, TurnEffectKind.DamageAll, SpiceEffectTarget.AllEnemies, null, 35m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>沙虫牙齿（无厌沙虫 TheInsatiable，Boss）——第 6 回合开始时击晕所有敌人。</summary>
[CustomID("insatiable_fang")]
public sealed class InsatiableFangSpice : SpiceModel
{
    public const string TitleKey = "insatiable_fang.title";
    public const string EffectKey = "insatiable_fang.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 0m, 6);
    public override TurnEffect? GetTurnEffect(SachetGrade grade) =>
        new(6, TurnEffectKind.StunAll, SpiceEffectTarget.AllEnemies, null, 0m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>腐脑（知识恶魔 KnowledgeDemon，Boss）——战斗开始时给予所有敌人 6 层瓦解。</summary>
[CustomID("rot_brain")]
public sealed class RotBrainSpice : SpiceModel
{
    public const string TitleKey = "rot_brain.title";
    public const string EffectKey = "rot_brain.effect";
    public override string TitleLocKey => TitleKey;
    public override bool IsBossSpice => true;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 6m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.AllEnemies, ModelDb.GetId<DisintegrationPower>(), 6m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>巨大棘刺（棘刺蟾蜍 SpinyToad）——战斗开始时获得 2 层荆棘。</summary>
[CustomID("spiny_thorn")]
public sealed class SpinyThornSpice : SpiceModel
{
    public const string TitleKey = "spiny_thorn.title";
    public const string EffectKey = "spiny_thorn.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<ThornsPower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

// ============================================================================================
// spice.md v2 新增（7 种；荣耀 3 精英均不限单件——维持"仅 Boss 房掉落限单件"）
// ============================================================================================

/// <summary>缩小甲壳（缩小甲虫 ShrinkerBeetle）——战斗开始时全场（含自己与队友）获得 2 层缩小。</summary>
[CustomID("shrink_shell")]
public sealed class ShrinkShellSpice : SpiceModel
{
    public const string TitleKey = "shrink_shell.title";
    public const string EffectKey = "shrink_shell.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 2m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.AllCreatures, ModelDb.GetId<ShrinkPower>(), 2m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>海洋藻（海洋混混 Seapunk）——战斗开始时获得 5 点格挡。</summary>
[CustomID("seaweed")]
public sealed class SeaweedSpice : SpiceModel
{
    public const string TitleKey = "seaweed.title";
    public const string EffectKey = "seaweed.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 5m);
    public override InstantGainBlockEffect? GetCombatStartBlockEffect(SachetGrade grade) => new(5m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>外骨骼（外骨骼虫 Exoskeleton）——战斗开始时获得 20 层难以杀灭。</summary>
[CustomID("exoskeleton_plate")]
public sealed class ExoskeletonPlateSpice : SpiceModel
{
    public const string TitleKey = "exoskeleton_plate.title";
    public const string EffectKey = "exoskeleton_plate.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 20m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<HardToKillPower>(), 20m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>异螨口器（异螨 Myte）——战斗开始时给予随机敌人 5 层中毒。</summary>
[CustomID("myte_mouthpart")]
public sealed class MyteMouthpartSpice : SpiceModel
{
    public const string TitleKey = "myte_mouthpart.title";
    public const string EffectKey = "myte_mouthpart.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 5m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.RandomEnemy, ModelDb.GetId<PoisonPower>(), 5m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>机甲核心（机甲骑士 MechaKnight，第 3 幕精英）——战斗开始时获得 1 层人工制品。</summary>
[CustomID("mecha_core")]
public sealed class MechaCoreSpice : SpiceModel
{
    public const string TitleKey = "mecha_core.title";
    public const string EffectKey = "mecha_core.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 1m);
    public override InstantPowerEffect? GetCombatStartEffect(SachetGrade grade) =>
        new(SpiceEffectTarget.Self, ModelDb.GetId<ArtifactPower>(), 1m);
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>灵魂之眼（灵魂枢纽 SoulNexus，第 3 幕精英）——每场战斗第一张攻击牌造成双倍伤害。</summary>
[CustomID("soul_eye")]
public sealed class SoulEyeSpice : SpiceModel
{
    public const string TitleKey = "soul_eye.title";
    public const string EffectKey = "soul_eye.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 0m);
    public override bool WantsFirstAttackDouble(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

/// <summary>灵质（骑士团伙 KnightsElite 遭遇，第 3 幕精英）——每场战斗打出的第三张能力牌会额外重放一次。</summary>
[CustomID("ectoplasm")]
public sealed class EctoplasmSpice : SpiceModel
{
    public const string TitleKey = "ectoplasm.title";
    public const string EffectKey = "ectoplasm.effect";
    public override string TitleLocKey => TitleKey;
    public override bool AppliesToGrade(SachetGrade grade) => true;
    public override string GetEffectText(SachetGrade grade) => RenderEffectText(EffectKey, 0m);
    public override bool WantsThirdPowerReplay(SachetGrade grade) => true;
    public override Task ApplyCombatStart(Player player, SachetGrade grade) => Task.CompletedTask;
}

