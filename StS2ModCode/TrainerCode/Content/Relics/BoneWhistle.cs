using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using TrainerMod.Content.Monsters;
using TrainerMod.Content.Powers;
using TrainerMod.Systems;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using TrainerMod.Content.Cards;
using TrainerMod.Localization;

namespace TrainerMod.Content.Relics;

[Pool(typeof(TrainerRelicPool))]
public partial class BoneWhistle : CustomRelicModel
{
    internal bool Enhanced => this is BoneHorn;
    public override RelicRarity Rarity => RelicRarity.Starter;
    public override RelicModel? GetUpgradeReplacement() => Enhanced ? null : ModelDb.Relic<BoneHorn>();
    public override bool SpawnsPets => true;
    public override bool AddsPet => true;
    private const string RelicDir = Trainer.ResourceRoot + "/images/relics/";
    protected override string IconBaseName => Enhanced ? "bone_horn" : "bone_whistle";
    public override string PackedIconPath => RelicDir + IconBaseName + ".png";
    protected override string PackedIconOutlinePath => RelicDir + IconBaseName + "_outline.png";
    protected override string BigIconPath => RelicDir + "big/" + IconBaseName + ".png";

    // 位序与下方列表一一对应，存档兼容要求新物种只追加。
    [SavedProperty] public int RecruitedBeasts { get; set; }
    [SavedProperty] public int ActiveBeasts { get; set; }
    // 每个位置用 4 位保存物种编号 + 1，0 为空。旧存档按原召唤顺序恢复。
    [SavedProperty] public int FormationOrder { get; set; }
    private const int SpeciesCount = 13;

    // Species indices are stable across formation changes. Old runs have no juice entries.
    [SavedProperty] public int[] JuiceHp { get; set; } = [];

    internal static int PermanentHpBonus(Player player, BeastChoice choice) =>
        HoneydewTrainer.BonusFor(player, choice) +
        (player.Relics.OfType<BoneWhistle>().FirstOrDefault()?.JuiceFor(choice.Bit) ?? 0);

    internal int JuiceFor(int bit)
    {
        if (!System.Numerics.BitOperations.IsPow2(bit)) return 0;
        int index = System.Numerics.BitOperations.Log2((uint)bit);
        return index < JuiceHp.Length ? JuiceHp[index] : 0;
    }

    internal void AddJuice(int bit, int amount)
    {
        if (amount <= 0 || (Roster & bit) == 0 || !System.Numerics.BitOperations.IsPow2(bit)) return;
        var values = new int[Math.Max(SpeciesCount, JuiceHp.Length)];
        JuiceHp.CopyTo(values, 0);
        values[System.Numerics.BitOperations.Log2((uint)bit)] += amount;
        JuiceHp = values;
    }
    internal int[] OrderedTeam()
    {
        var bits = new List<int>(3);
        for (int i = 0; i < 3; i++)
        {
            int id = (FormationOrder >> (4*i)) & 15;
            if (id is < 1 or > SpeciesCount) continue;
            int bit = 1 << (id-1);
            if ((Team & bit) != 0 && !bits.Contains(bit)) bits.Add(bit);
        }
        for (int bit=1; bit < (1 << SpeciesCount) && bits.Count<3; bit<<=1)
            if ((Team & bit)!=0 && !bits.Contains(bit)) bits.Add(bit);
        return bits.ToArray();
    }

    internal bool SetFormation(params int[] bits)
    {
        if (bits.Length is < 1 or > 3) return false;
        int order=0, mask=0;
        for (int i=0; i<bits.Length; i++)
        {
            int bit=bits[i];
            if (!System.Numerics.BitOperations.IsPow2(bit) || (bit & Roster)==0 || (mask & bit)!=0) return false;
            mask |= bit;
            order |= (1 + System.Numerics.BitOperations.Log2((uint)bit)) << (4*i);
        }
        ActiveBeasts=mask;
        FormationOrder=order;
        return true;
    }

    private int Roster => RecruitedBeasts | 1;
    private int Team => ActiveBeasts == 0 ? 1 : ActiveBeasts & Roster;
    internal const string BeastIcon = Trainer.ResourceRoot + "/images/charui/trainer/beast_team.png";

    // 只读视图按屏幕从左到右排列：替补、后排、中排、前排。
    internal IEnumerable<(BeastChoice Choice, int Rank)> InspectTeam()
    {
        var order = OrderedTeam();
        return Choices.Where(c => (Roster & c.Bit) != 0)
            .Select(c => (Choice:c, Rank:Array.IndexOf(order,c.Bit)+1))
            .OrderByDescending(entry => entry.Rank == 0 ? 4 : entry.Rank);
    }

    internal static IReadOnlyList<BeastChoice> Choices => [
        ModelDb.Card<WolfChoice>(),
        ModelDb.Card<RatChoice>(),
        ModelDb.Card<TurtleChoice>(),
        ModelDb.Card<RabbitChoice>(),
        ModelDb.Card<HawkChoice>(),
        ModelDb.Card<StitchedChoice>(),
        ModelDb.Card<FoxChoice>(),
        ModelDb.Card<BearChoice>(),
        ModelDb.Card<LionChoice>(),
        ModelDb.Card<ElephantChoice>(),
        ModelDb.Card<ExperimentChoice>(),
        ModelDb.Card<BoarChoice>(),
        ModelDb.Card<VultureChoice>(),
    ];
    protected override IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips =>
        [TrainerHoverTips.Beasts, TrainerHoverTips.Position(1, Enhanced), TrainerHoverTips.Position(2, Enhanced), TrainerHoverTips.Position(3, Enhanced)];

    private BeastChoice Option(BeastChoice model) =>
        (BeastChoice)Owner.RunState.CreateCard(model, Owner);

    public override async Task BeforeCombatStart()
    {
        var ctx = new BlockingPlayerChoiceContext();
        var team = OrderedTeam();
        for (int i=0; i<team.Length; i++)
        {
            var choice = Choices.Single(c => c.Bit == team[i]);
            if (await choice.Summon(ctx, Owner) is not { } pet ||
                BeastCommands.GetCommandPower(pet) is not { } power) continue;
            if (await FormationPower.Assign(ctx, pet, power, i + 1, Enhanced) is not { } position) continue;
            int hp = position.StartingMaxHp + PermanentHpBonus(Owner, choice);
            if (hp > 0)
                await CreatureCmd.GainMaxHp(pet, hp);
            if (power.Rank == 2 && Owner.Relics.OfType<SilverBellTrainer>().Any())
            {
                await PowerCmd.Apply<StrengthPower>(ctx, pet, 1, Owner.Creature, null);
                await PowerCmd.Apply<DexterityPower>(ctx, pet, 1, Owner.Creature, null);
            }
            if (position.StartingStrength > 0)
                await PowerCmd.Apply<StrengthPower>(ctx, pet, position.StartingStrength, Owner.Creature, null);
        }
        BeastLayout.LockFormation(Owner);
        foreach (var pet in BeastCommands.GetBeasts(Owner)) BeastLayout.ArrangeOne(pet);
    }

    // 该钩子按玩家依次调用，不能在此等待任何玩家输入。
    public override Task BeforeCombatRewardOffered(RewardsSet rewards, CombatRoom room)
    {
        AddRecruitment(rewards, room.RoomType);
        return Task.CompletedTask;
    }

    internal void AddRecruitment(RewardsSet rewards, RoomType room)
    {
        if (rewards.Player != Owner || rewards.Rewards.Any(r => r is BeastRecruitReward)) return;
        int start = RewardStart(room);
        if (start != 0) rewards.Rewards.Add(new BeastRecruitReward(Owner, start));
    }

    internal static int TierMask(int start) => start switch { 1 => (7 << 1) | (1 << 11), 4 => (7 << 4) | (1 << 12), 7 => 15 << 7, _ => 0 };

    // New species are appended for save compatibility, so tiers need not be contiguous.
    internal static IReadOnlyList<BeastChoice> Candidates(int start, int omitted = 3) =>
        Choices.Where(c => (TierMask(start) & c.Bit) != 0)
            .Where((_, i) => i != omitted).ToArray();

    internal int RewardStart(RoomType room)
    {
        int start = room switch { RoomType.Monster => 1, RoomType.Elite => 4, RoomType.Boss => 7, _ => 0 };
        return start > 0 && (Roster & TierMask(start)) == 0 ? start : 0;
    }

    internal void Recruit(int start, int bit)
    {
        if (start is not (1 or 4 or 7) || (Roster & TierMask(start)) != 0 ||
            !System.Numerics.BitOperations.IsPow2(bit) || (bit & TierMask(start)) == 0) return;
        var team = OrderedTeam();
        RecruitedBeasts |= bit;
        if (team.Length < 3) SetFormation([.. team, bit]);
    }

    internal bool SetTeam(int mask)
    {
        if ((mask & ~Roster) != 0 || System.Numerics.BitOperations.PopCount((uint)mask) is < 1 or > 3) return false;
        return SetFormation(Enumerable.Range(0,SpeciesCount).Select(i=>1<<i).Where(b=>(mask&b)!=0).ToArray());
    }

    public override bool TryModifyRestSiteOptions(Player player, ICollection<RestSiteOption> options)
    {
        if (player != Owner) return false;
        options.Add(new LegionOption(player, this));
        return true;
    }

    private sealed class LegionOption(Player player, BoneWhistle whistle) : RestSiteOption(player)
    {
        public override string OptionId => "TRAINER_LEGION";
        public override async Task<bool> OnSelect()
        {
            var options = Choices.Where(c => (whistle.Roster & c.Bit) != 0).Select(whistle.Option).ToList();
            var order = whistle.OrderedTeam();
            foreach (var option in options)
            {
                option.DraftRank = Array.IndexOf(order, option.Bit);
                option.Enhanced = whistle.Enhanced;
            }
            var prefs = new CardSelectorPrefs(new LocString("cards", TrainerStrings.Prefix + "TEAM.prompt"), 1, Math.Min(3, options.Count))
            {
                RequireManualConfirmation = true, Cancelable = true,
                ShouldGlowGold = c => c is BeastChoice beast && (whistle.Team & beast.Bit) != 0
            };
            var picked = (await CardSelectCmd.FromSimpleGrid(new BlockingPlayerChoiceContext(), options, Owner, prefs))
                .OfType<BeastChoice>().ToArray();
            if (picked.Length is >= 1 and <= 3)
                whistle.SetFormation(picked.Select(b=>b.Bit).ToArray());
            // 返回 false 保留休息处行动与本选项，允许重新编队。
            return false;
        }
    }

    [HarmonyPatch(typeof(RestSiteOption), "get_IconPath")]
    internal static class LegionIconPatch
    {
        private static void Postfix(RestSiteOption __instance, ref string __result)
        {
            if (__instance is LegionOption) __result = BeastIcon;
        }
    }
}
