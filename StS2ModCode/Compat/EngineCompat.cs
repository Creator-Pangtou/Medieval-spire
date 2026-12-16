using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Compat;

/// <summary>
/// 0.111 / 0.113 双版本兼容层：两版之间有几处成员签名/位置变化，直接调用只能编译进一个版本，
/// 另一个版本会在 JIT 解析 memberref 时炸掉（MissingMethod/TypeLoadException）。
///
/// 这里统一用反射在运行时选择当前版本可用的重载。只用于这些差异点，正常逻辑不要走这里。
///
/// 已知差异（0.111 → 0.113）：
///   · CreatureCmd.LoseMaxHp 第 4 参：bool isFromCard → CardModel? cardSource
///   · Player.PopulateCombatState 第 2 参：CombatState → ICombatState
///   · CardReward 构造：4 参 → 5 参（多一个 CardSelectorStack）
///   · RelicReward(RelicRarity, Player)：2 参 → 3 参（多一个可选 Rng）
///   · 商店货架：0.111 在 MerchantRoom.Inventories；0.113 搬到 RunManager.MerchantSynchronizer
/// </summary>
internal static class EngineCompat
{
    // ------------------------------------------------- 非战斗生成随机流

    private static PropertyInfo? _nonCombatRngProperty;
    private static bool _nonCombatRngChecked;

    /// <summary>
    /// 取「非战斗生成」随机流。0.113+ 是每玩家的 <c>PlayerRng.NonCombatGeneration</c>；
    /// 0.111 没有这条流，退回 run 级 <c>RunState.Rng.Niche</c>（0.111 本体战锤 WarHammer 同款）。
    /// 随机流决定洗牌顺序，多人两端必须走同一条 → 只能按版本选，不能用别的流凑。
    /// </summary>
    internal static Rng NonCombatGenerationRng(Player player)
    {
        if (!_nonCombatRngChecked)
        {
            _nonCombatRngChecked = true;
            _nonCombatRngProperty = typeof(Player).GetProperty("PlayerRng")
                ?.PropertyType.GetProperty("NonCombatGeneration");
        }

        if (_nonCombatRngProperty?.GetValue(player.PlayerRng) is Rng rng) return rng;
        return player.RunState.Rng.Niche;
    }

    // ---------------------------------------------------------------- LoseMaxHp

    private static MethodInfo? _loseMaxHp;

    /// <summary>0.111 传 bool（是否来自卡牌），0.113 传卡牌本身；本模组两处调用都来自卡牌。</summary>
    internal static async Task LoseMaxHpAsync(
        PlayerChoiceContext choiceContext, Creature creature, decimal amount, CardModel? cardSource)
    {
        _loseMaxHp ??= typeof(CreatureCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .FirstOrDefault(m =>
            {
                ParameterInfo[] ps = m.GetParameters();
                return m.Name == "LoseMaxHp"
                       && ps.Length >= 4
                       && ps[0].ParameterType == typeof(PlayerChoiceContext)
                       && ps[1].ParameterType == typeof(Creature)
                       && ps[2].ParameterType == typeof(decimal);
            });

        if (_loseMaxHp == null)
        {
            MainFile.Logger.Error("[StS2Mod] 未找到 CreatureCmd.LoseMaxHp，扣最大生命未生效");
            return;
        }

        ParameterInfo[] parameters = _loseMaxHp.GetParameters();
        object?[] args = parameters[3].ParameterType == typeof(bool)
            ? new object?[] { choiceContext, creature, amount, cardSource != null }
            : new object?[] { choiceContext, creature, amount, cardSource };

        if (_loseMaxHp.Invoke(null, args) is Task task)
        {
            await task;
        }
    }

    // ---------------------------------------------------------------- Damage

    private static MethodInfo? _damage;

    /// <summary>
    /// 0.111 的 CreatureCmd.Damage 是 7 参；0.113 把末参换成 8 参（多一个 ModifyDamageHookType，
    /// 默认 All）。旧签名在 0.113 已被删除，所以这里运行时选可用重载，0.113 补 All。
    /// </summary>
    internal static async Task<IEnumerable<DamageResult>> DamageAsync(
        PlayerChoiceContext choiceContext, IEnumerable<Creature> targets, decimal amount,
        ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        _damage ??= typeof(CreatureCmd)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m =>
            {
                ParameterInfo[] ps = m.GetParameters();
                return m.Name == "Damage"
                       && ps.Length >= 7
                       && ps[0].ParameterType == typeof(PlayerChoiceContext)
                       && ps[1].ParameterType == typeof(IEnumerable<Creature>)
                       && ps[2].ParameterType == typeof(decimal)
                       && ps[3].ParameterType == typeof(ValueProp);
            })
            .OrderByDescending(m => m.GetParameters().Length)
            .FirstOrDefault();

        if (_damage == null)
        {
            MainFile.Logger.Error("[StS2Mod] 未找到 CreatureCmd.Damage(ctx, targets, amount, props, ...)");
            return Array.Empty<DamageResult>();
        }

        ParameterInfo[] parameters = _damage.GetParameters();
        object?[] args = new object?[parameters.Length];
        args[0] = choiceContext;
        args[1] = targets;
        args[2] = amount;
        args[3] = props;
        args[4] = dealer;
        args[5] = cardSource;
        args[6] = cardPlay;
        for (int i = 7; i < parameters.Length; i++)
        {
            if (parameters[i].HasDefaultValue)
                args[i] = parameters[i].DefaultValue;
            else if (parameters[i].ParameterType.IsEnum)
                args[i] = Enum.Parse(parameters[i].ParameterType, "All");
            else
                args[i] = null;
        }

        if (_damage.Invoke(null, args) is Task<IEnumerable<DamageResult>> task)
        {
            return await task;
        }

        return Array.Empty<DamageResult>();
    }

    // ------------------------------------------------------- PopulateCombatState

    private static MethodInfo? _populateCombatState;

    /// <summary>把牌库铺进战斗状态（两版参数类型不同：CombatState / ICombatState）。</summary>
    internal static void PopulateCombatState(Player player, Rng rng, ICombatState state)
    {
        _populateCombatState ??= typeof(Player)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(m =>
            {
                ParameterInfo[] ps = m.GetParameters();
                return m.Name == "PopulateCombatState"
                       && ps.Length == 2
                       && ps[0].ParameterType == typeof(Rng);
            });

        try
        {
            _populateCombatState?.Invoke(player, new object?[] { rng, state });
        }
        catch (Exception e)
        {
            MainFile.Logger.Error("[StS2Mod] PopulateCombatState 调用失败: " + e.GetBaseException().Message);
        }
    }

    // --------------------------------------------------------------- 奖励构造

    /// <summary>构造 CardReward：0.111 是 4 参，0.113 多一个可选的 CardSelectorStack。</summary>
    internal static CardReward CreateCardReward(CardCreationOptions options, int cardCount, Player player)
    {
        foreach (ConstructorInfo ctor in typeof(CardReward).GetConstructors())
        {
            ParameterInfo[] ps = ctor.GetParameters();
            if (ps.Length < 3
                || ps[0].ParameterType != typeof(CardCreationOptions)
                || ps[1].ParameterType != typeof(int)
                || ps[2].ParameterType != typeof(Player))
            {
                continue;
            }

            object?[] args = FillOptionalArgs(ps, 3);
            args[0] = options;
            args[1] = cardCount;
            args[2] = player;
            return (CardReward)ctor.Invoke(args);
        }

        throw new InvalidOperationException("CardReward(CardCreationOptions, int, Player, ...) 构造未找到");
    }

    /// <summary>构造指定稀有度的 RelicReward：0.111 是 2 参，0.113 多一个可选的 Rng。</summary>
    internal static RelicReward CreateRelicReward(RelicRarity rarity, Player player)
    {
        foreach (ConstructorInfo ctor in typeof(RelicReward).GetConstructors())
        {
            ParameterInfo[] ps = ctor.GetParameters();
            if (ps.Length < 2
                || ps[0].ParameterType != typeof(RelicRarity)
                || ps[1].ParameterType != typeof(Player))
            {
                continue;
            }

            object?[] args = FillOptionalArgs(ps, 2);
            args[0] = rarity;
            args[1] = player;
            return (RelicReward)ctor.Invoke(args);
        }

        throw new InvalidOperationException("RelicReward(RelicRarity, Player, ...) 构造未找到");
    }

    private static object?[] FillOptionalArgs(ParameterInfo[] ps, int fixedCount)
    {
        object?[] args = new object?[ps.Length];
        for (int i = fixedCount; i < ps.Length; i++)
        {
            args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue : null;
        }
        return args;
    }

    // ------------------------------------------------------------ 商店货架快照

    /// <summary>
    /// 取「自己这个玩家」当前商店货架上的遗物 entry，拼成 <c>|</c> 分隔串。
    /// 0.113 从 MerchantSynchronizer 取；0.111 从 MerchantRoom.Inventories 按玩家槽位取。
    /// 两边的 MerchantInventory / MerchantRelicEntry 类型本身没变，所以取得实例后可以直接用。
    /// </summary>
    internal static string SnapshotShopRelicEntries(Player owner, MerchantRoom room)
    {
        MerchantInventory? inventory = GetSynchronizedInventory(owner) ?? GetLegacyInventory(owner, room);
        if (inventory == null) return "";

        return string.Join("|", inventory.RelicEntries
            .Select(entry => entry.Model?.Id.Entry)
            .OfType<string>());
    }

    private static PropertyInfo? _merchantSynchronizerProperty;
    private static bool _merchantSynchronizerChecked;

    private static MerchantInventory? GetSynchronizedInventory(Player owner)
    {
        try
        {
            if (!_merchantSynchronizerChecked)
            {
                _merchantSynchronizerChecked = true;
                _merchantSynchronizerProperty = typeof(RunManager).GetProperty("MerchantSynchronizer");
            }

            if (_merchantSynchronizerProperty == null) return null;

            object? synchronizer = _merchantSynchronizerProperty.GetValue(RunManager.Instance);
            if (synchronizer == null) return null;

            MethodInfo? getInventoryFor = synchronizer.GetType().GetMethod(
                "GetInventoryFor", BindingFlags.Public | BindingFlags.Instance, null,
                new[] { typeof(Player) }, null);
            return getInventoryFor?.Invoke(synchronizer, new object?[] { owner }) as MerchantInventory;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn("[StS2Mod] MerchantSynchronizer 取货架失败: " + e.GetBaseException().Message);
            return null;
        }
    }

    private static PropertyInfo? _roomInventoriesProperty;
    private static bool _roomInventoriesChecked;

    private static MerchantInventory? GetLegacyInventory(Player owner, MerchantRoom room)
    {
        try
        {
            if (!_roomInventoriesChecked)
            {
                _roomInventoriesChecked = true;
                _roomInventoriesProperty = typeof(MerchantRoom).GetProperty("Inventories");
            }

            if (_roomInventoriesProperty == null) return null;
            if (_roomInventoriesProperty.GetValue(room) is not IList inventories) return null;

            int slot = owner.RunState.GetPlayerSlotIndex(owner);
            if (slot < 0 || slot >= inventories.Count) return null;
            return inventories[slot] as MerchantInventory;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn("[StS2Mod] MerchantRoom.Inventories 取货架失败: " + e.GetBaseException().Message);
            return null;
        }
    }
}
