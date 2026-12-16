using System.Collections.Generic;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Spices.Catalog;

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 掉落表：击杀的怪（monster Entry）/ 遭遇胜利（encounter Entry）→ 香料。
/// 键 = 游戏内规范 Entry（大写蛇形，与 loc 键同源，序数比较）；中文名只作配置注释。
/// ForVictory 按固定排序返回候选（发放侧再按 Owned 去重）。
/// </summary>
public static class SpiceDropCatalog
{
    private static readonly Dictionary<string, ModelId> MonsterDrops = new()
    {
        ["VANTOM"] = ModelDb.GetId<InkMudSpice>(),
        ["CEREMONIAL_BEAST"] = ModelDb.GetId<RitualHornSpice>(),
        ["SLITHERING_STRANGLER"] = ModelDb.GetId<StranglerSkinSpice>(),
        ["FLYCONID"] = ModelDb.GetId<FlyconidSporeSpice>(),
        ["LAGAVULIN_MATRIARCH"] = ModelDb.GetId<LagavulinClawSpice>(),
        ["WATERFALL_GIANT"] = ModelDb.GetId<WaterfallMossSpice>(),
        ["SOUL_FYSH"] = ModelDb.GetId<SoulfishInnardsSpice>(),
        ["SEWER_CLAM"] = ModelDb.GetId<SewerPearlSpice>(),
        ["GREMLIN_MERC"] = ModelDb.GetId<GremlinHornSpice>(),
        ["THE_INSATIABLE"] = ModelDb.GetId<InsatiableFangSpice>(), // 勘误：游戏内"无厌沙虫"
        ["KNOWLEDGE_DEMON"] = ModelDb.GetId<RotBrainSpice>(),
        ["SPINY_TOAD"] = ModelDb.GetId<SpinyThornSpice>(),
        ["SHRINKER_BEETLE"] = ModelDb.GetId<ShrinkShellSpice>(),
        ["SEAPUNK"] = ModelDb.GetId<SeaweedSpice>(),
        ["EXOSKELETON"] = ModelDb.GetId<ExoskeletonPlateSpice>(),
        ["MYTE"] = ModelDb.GetId<MyteMouthpartSpice>(),
        ["MECHA_KNIGHT"] = ModelDb.GetId<MechaCoreSpice>(),
        ["SOUL_NEXUS"] = ModelDb.GetId<SoulEyeSpice>(),
        //第二批（2026-12-03）
        ["BYRDONIS"] = ModelDb.GetId<ByrdonisBeakSpice>(),
        ["BYGONE_EFFIGY"] = ModelDb.GetId<EffigyScytheSpice>(),
        ["PHROG_PARASITE"] = ModelDb.GetId<PhrogParasiteSpice>(),
        ["SKULKING_COLONY"] = ModelDb.GetId<PollutedCoralSpice>(),
        ["PHANTASMAL_GARDENER"] = ModelDb.GetId<GardenFinSpice>(),
        ["TERROR_EEL"] = ModelDb.GetId<TerrorEelEyeSpice>(),
        ["INFESTED_PRISM"] = ModelDb.GetId<InfectedTetrahedronSpice>(),
        ["ENTOMANCER"] = ModelDb.GetId<HiveSpice>(),
        ["THIEVING_HOPPER"] = ModelDb.GetId<HopperWingSpice>(),
        ["SLUDGE_SPINNER"] = ModelDb.GetId<SiltShellSpice>(),
        ["MAWLER"] = ModelDb.GetId<MawlerTailSpice>(),
        ["LIVING_FOG"] = ModelDb.GetId<CannedFogSpice>(),
        ["SNAPPING_JAXFRUIT"] = ModelDb.GetId<FlashFruitSpice>(),
        ["HAUNTED_SHIP"] = ModelDb.GetId<GoldenBarnacleSpice>(),
    };

    /// <summary>无独立可击杀怪、须按遭遇胜利判定的（帝皇蟹/同族小队/骑士团伙/千足虫/史莱姆）。</summary>
    private static readonly Dictionary<string, ModelId> EncounterDrops = new()
    {
        ["THE_KIN_BOSS"] = ModelDb.GetId<KinRotSpice>(),
        ["KAISER_CRAB_BOSS"] = ModelDb.GetId<KaiserRocketSpice>(),
        ["KNIGHTS_ELITE"] = ModelDb.GetId<EctoplasmSpice>(),
        //第二批：千足虫三段没有独立 monsters.name，走遭遇；史莱姆中/小均可，按史莱姆遭遇映射。
        ["DECIMILLIPEDE_ELITE"] = ModelDb.GetId<MillipedeSlimeSpice>(),
        ["SLIMES_NORMAL"] = ModelDb.GetId<SlimeGooSpice>(),
        ["SLIMES_WEAK"] = ModelDb.GetId<SlimeGooSpice>(),
    };

    /// <summary>按掉落表顺序枚举（怪物 Entry → 药材），供药材图鉴展示。</summary>
    public static IEnumerable<KeyValuePair<string, ModelId>> MonsterDropEntries => MonsterDrops;

    /// <summary>按掉落表顺序枚举（遭遇 Entry → 药材），供药材图鉴展示。</summary>
    public static IEnumerable<KeyValuePair<string, ModelId>> EncounterDropEntries => EncounterDrops;

    /// <summary>反查某药材的掉落来源；两个 Entry 都为 null 表示无击杀来源（初始药材治愈草）。</summary>
    public static bool TryGetDropSource(ModelId spiceId, out string? monsterEntry, out string? encounterEntry)
    {
        monsterEntry = MonsterDrops.FirstOrDefault(kv => kv.Value == spiceId).Key;
        encounterEntry = EncounterDrops.FirstOrDefault(kv => kv.Value == spiceId).Key;
        return monsterEntry != null || encounterEntry != null;
    }

    private static bool _verified;

    /// <summary>按本场死怪(去重规范 id)与遭遇 id 返回候选香料（固定排序）。</summary>
    public static IEnumerable<ModelId> ForVictory(IReadOnlyCollection<ModelId> killed, string? encounterEntry)
    {
        EnsureVerified();

        List<ModelId> got = new();
        if (killed.Count > 0)
        {
            HashSet<string> entries = new(killed.Select(k => k.Entry));
            foreach ((string entry, ModelId spice) in MonsterDrops)
            {
                if (entries.Contains(entry))
                    got.Add(spice);
            }
        }
        if (encounterEntry != null && EncounterDrops.TryGetValue(encounterEntry, out ModelId? enc) && enc != null)
            got.Add(enc);

        return got.Distinct().OrderBy(s => s.Entry);
    }

    /// <summary>一次性校验表内 Entry 都真实存在（拼错/勘误立即告警），不阻塞流程。</summary>
    private static void EnsureVerified()
    {
        if (_verified)
            return;
        _verified = true;

        foreach ((string entry, _) in MonsterDrops)
        {
            if (!LocString.Exists("monsters", entry + ".name"))
                GD.PushWarning($"[StS2Mod] 香料掉落表: monsters 表缺 {entry}.name —— 表项可能已失效或拼错");
        }
        foreach ((string entry, _) in EncounterDrops)
        {
            if (!LocString.Exists("encounters", entry + ".title"))
                GD.PushWarning($"[StS2Mod] 香料掉落表: encounters 表缺 {entry}.title —— 表项可能已失效或拼错");
        }
    }
}
