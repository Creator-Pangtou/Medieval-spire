using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Testing;

/// <summary>
/// 【测试功能】把**其他角色池**的牌注入盗贼的卡池，让它们能在**卡牌奖励与商店**里出现。
///
/// 规则（作者 2026-10-08 定的）：**每场 run 开始时**，从每个其他角色的卡池里
/// 各随机抽 **普通 / 罕见 / 稀有各一张**。7 个其他角色 → 21 张。
///
/// **2026-10-12 追加**：玩家可以在模组配置里逐个角色勾选"允许盗贼取用哪些角色的卡牌"，
/// 取消勾选的角色整池跳过（<see cref="StealFilter"/>）；该设置**按玩家**同步，
/// 所以两个玩家都玩盗贼时各按各的勾选（见 `StealFilter` 的同步协议）。
///
/// # ⚠️ 这是临时测试内容，整块可以无痛删掉
/// **删除本目录（`ThiefCode/Testing/`）即彻底移除**：那块逻辑只有这里的两个文件，
/// 没有改任何既有文件、没有往存档里写任何东西、也没有在 `MainFile` 里注册什么
/// （补丁类由 MainFile 的"扫程序集里的 [HarmonyPatch]"自动发现）。
/// 删掉之后已在进行中的 run 也只是"不再注入"——不会坏档（注入的牌本身从来没被写进任何地方，
/// 每次都是从这个函数现算的）。
///
/// # 注入点：`CardPoolModel.GetUnlockedCards`（见 <see cref="CrossPoolInjectionPatch"/>）
/// 本体所有"按卡池造牌"的路都汇到它：
///  · 卡牌奖励 → `CardCreationOptions.GetPossibleCards(player)` → `CardPools.SelectMany(p => p.GetUnlockedCards(...))`；
///  · 商店 → `MerchantInventory.PopulateCharacterCardEntries()` 直接调它。
/// 所以"给盗贼池追加几张"一处就够，而且**不碰 `AllCards`/`AllCardIds`** ——
/// 这一点是刻意的：`CardModel.Pool` 是靠 `pool.AllCardIds.Contains(Id)` 反查的，
/// 一旦把这些外来牌塞进盗贼池的 `AllCardIds`，它们的"本家池"就可能被解析成盗贼池
/// （卡框/能量图标会变成盗贼的，盗贼自己的「其他颜色/非黑色」判据也会把它们误认成自己人）。
///
/// # 抽牌为什么不用引擎的 Rng
/// 用的是**局内种子 + 池 id + 稀有度**的稳定哈希（<see cref="StableIndex"/>），而不是
/// `runState.Rng` 的某条流——三个好处：
///  1. **不消耗本局的随机流**（否则会给本体的生成序列平白加偏移）；
///  2. **读档后复算结果完全一致**（纯函数，不依赖任何"抽到第几次"的状态）；
///  3. **两边客户端结果一致**（多人 lockstep 安全，不需要同步任何东西）。
/// 另外 `Rng` 的构造函数在两个版本里签名不同（0.107 是 `(uint, int)`、0.111 是 `(ulong)`），
/// 用哈希就绕开了这处 `#if BETA` 分叉。
/// </summary>
public static class CrossPoolInjection
{
    /// <summary>要抽的三档稀有度（设计稿：普通 / 罕见 / 稀有各一张）。</summary>
    private static readonly CardRarity[] _rarities =
        [CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare];

    /// <summary>本局已经抽好的那一批（<c>null</c> = 这个种子还没算过）。</summary>
    private static string? _drawnForSeed;

    private static List<CardModel> _drawn = [];

    /// <summary>上次抽取时被黑名单剔掉了多少张（只为日志好看，见 <see cref="IsUsableByThief"/>）。</summary>
    private static int _lastExcluded;

    /// <summary>上次抽取时**实际用到**的其他角色池数量（已扣掉被玩家屏蔽的；只为日志好看）。</summary>
    private static int _lastPoolCount;

    private static bool _subscribed;

    /// <summary>
    /// 当前 run 的随机种子（只用作抽取的输入）。
    /// 三级兜底，任何一级拿到就够：
    ///  1. `RunManager.Instance.State`（**private**，靠 csproj 里的 Krafs.Publicizer 可见 ——
    ///     本工程注释写明"允许访问原本 private/protected 成员"，这是第一个用它的地方，
    ///     所以外面套了 try/catch：万一运行期被 CLR 拦下，就退到下面两级）；
    ///  2. `RunManager.Instance.History?.Seed`（public，但不确定是不是 run 一开始就写好了）；
    ///  3. 自己在 <see cref="RunManager.RunStarted"/> 里存的 run（新开的 run 一定有，
    ///     读档进来的没有 —— 那种情况靠上面两级）。
    /// 三级都拿不到就返回 null → 本局不注入（**宁可没有这个功能，也不让补丁抛异常**）。
    /// </summary>
    private static string? CurrentSeed()
    {
        try
        {
            if (RunManager.Instance.State is { } state && !string.IsNullOrEmpty(state.Rng.StringSeed))
            {
                return state.Rng.StringSeed;
            }
        }
        catch
        {
            //忽略：走下面的兜底
        }

        try
        {
            if (RunManager.Instance.History is { Seed: { Length: > 0 } seed }) return seed;
        }
        catch
        {
            //忽略：走下面的兜底
        }

        return StealFilterSave.StashedRun?.Rng.StringSeed;
    }


    /// <summary>
    /// 本局"规范归属"：**谁能代表盗贼池的注入结果**。
    ///
    /// ⚠️ 为什么不能用"这次查池的人"（2026-10-14 线上分叉后改）：
    ///  · 旧实现用 `StealFilter.ResolveOwner(unlockState)` 反查发起者，再用**那位玩家的解锁态**
    ///    去查各**外来池**的 `GetUnlockedCards(...)` —— 而结果又按**种子**缓存（`_drawnForSeed`）。
    ///    于是两端各自被"**本机玩家**先触发的那一次查询"冻住了：主机冻出的批次含 `MACHINE_LEARNING`、
    ///    客户端那侧没有 → 同一张「白噪声」在两端的**候选集不同** → `State divergence`
    ///    （玩家日志实证：分叉点正是 `PlayCardAction CARD.WHITE_NOISE`；两份状态转储只差
    ///    "生成的那张牌"与 `CombatCardGeneration` 计数器 2676 vs 2674）。
    ///  · 修法：口径改成**与查询者无关** —— 取 run 玩家顺序里**第一个盗贼**（没有盗贼则取第一个玩家），
    ///    用**他的**解锁态与屏蔽表。`Player` 顺序随 run 状态下发、两端一致；同一玩家的 `UnlockState`
    ///    也随 run 状态下发（本体自己的卡池/奖励就靠它，必须一致）。
    ///  · 两个盗贼设置不同时以**顺序在前**的那位为准 —— 卡池是**全局模型**，本来就做不到"按人分"。
    /// </summary>
    private static (Player? Owner, UnlockState Unlock) ResolveCanonical(UnlockState fallback)
    {
        try
        {
            if (CurrentRun()?.Players is { Count: > 0 } players)
            {
                Player pick = players.FirstOrDefault(p => p.Character.CardPool is ThiefCardPool) ?? players[0];
                if (pick.UnlockState is { } unlock) return (pick, unlock);
            }
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】跨池注入：规范归属解析失败（退回按查询者推断）: {e.Message}");
        }

        return (StealFilter.ResolveOwner(fallback), fallback);
    }

    /// <summary>当前 run —— 与 <see cref="CurrentSeed"/> 同一套兜底，只是这里要的是整个 run。</summary>
    private static RunState? CurrentRun()
    {
        try
        {
            if (RunManager.Instance.State is { } state) return state;
        }
        catch
        {
            //忽略：走下面的兜底
        }

        return StealFilterSave.StashedRun;
    }

    /// <summary>本局要注入的牌（同一 run 内每次都返回同一批）。没有 run 或算不出来时返回空。</summary>
    public static List<CardModel> Extras(UnlockState unlockState, CardMultiplayerConstraint multiplayerConstraint)
    {
        try
        {
            Subscribe();

            if (CurrentSeed() is not { } seed) return [];

            //这次池查询归谁：**不再看"这次是谁查的池"** —— 见 ResolveCanonical 的注释（2026-10-14 分叉根因）。
            (Player? owner, UnlockState unlock) = ResolveCanonical(unlockState);

            //同一 run 内结果稳定（种子相同 = 同一局；手输同一个种子重开一局时也刻意给同一批）。
            //2026-10-12 起无条件缓存：屏蔽表已改成**随 run 同一下发的冻结表**（StealFilterSave），
            //局中不再变化，所以"先保守算一份、等消息再重算"那套没有了（那正是分叉源）。
            if (seed == _drawnForSeed) return _drawn;

            List<CardModel> drawn = Draw(unlock, multiplayerConstraint, seed, owner);

            _drawn = drawn;
            _drawnForSeed = seed;

            MainFile.Logger.Info(
                $"[{MainFile.ModId}] 【测试】跨池注入：{DescribeOwner(owner)}从 {_lastPoolCount} 个其他角色池各抽了 1 张、" +
                $"共 {drawn.Count} 张（黑名单剔除 {_lastExcluded} 张，种子 {seed}）：" +
                string.Join("、", drawn.Select(c => c.Id.Entry)));

            return drawn;
        }
        catch (Exception e)
        {
            //测试功能绝不能拖垮游戏：算不出来就当没有。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】跨池注入抽牌失败（本局不注入）: {e.Message}");
            return [];
        }
    }

    /// <summary>
    /// 本体的"角色池"全集（不含盗贼自己，也不含无色/事件/诅咒这些共享池），
    /// **再去掉被 <paramref name="owner"/> 在模组配置里屏蔽掉的角色**。
    ///
    /// 注意：屏蔽是**按池**做的，而抽取是**按池独立取哈希**的（`StableIndex` 带 poolId）——
    /// 所以屏蔽一个角色只会少掉那个池的 1~3 张，**其它角色的抽取结果逐字节不变**。
    /// </summary>
    private static List<CardPoolModel> OtherCharacterPools(Player? owner)
        => [.. ModelDb.AllCharacterCardPools
            .Where(pool => pool is not ThiefCardPool)
            .Where(pool => !StealFilter.IsPoolBlocked(pool, owner))
            .OrderBy(pool => pool.Id.Entry, StringComparer.Ordinal)];     //排序：结果与注册顺序无关（多人两端必须同序）

    /// <summary>日志用：这批牌是给谁抽的（看不清就明说）。</summary>
    private static string DescribeOwner(Player? owner)
        => owner is null
            ? "（归属玩家未知，按全体并集）"
            : $"玩家 {owner.NetId}（屏蔽表：{Fmt(StealFilter.EntriesOf(owner))}）";

    private static string Fmt(IReadOnlySet<string>? set)
        => set is null ? "未知" : set.Count == 0 ? "空 = 全允许" : string.Join(",", set);

    /// <summary>
    /// 抽取本体：每个其他角色池里，普通 / 罕见 / 稀有各取一张。
    /// 用的是该池自己的 `GetUnlockedCards`（照抄传入的解锁状态与多人约束），
    /// 所以不会把"单人限定"的牌塞进多人局、也不会捞到还没解锁的牌。
    /// 某个池缺某个稀有度（小体量的角色 mod 很常见）就跳过那一档，不报错。
    /// </summary>
    private static List<CardModel> Draw(
        UnlockState unlockState, CardMultiplayerConstraint multiplayerConstraint, string seed, Player? owner)
    {
        List<CardModel> result = [];
        int excluded = 0;

        List<CardPoolModel> pools = OtherCharacterPools(owner);
        _lastPoolCount = pools.Count;

        foreach (CardPoolModel pool in pools)
        {
            //先剔掉"盗贼根本打不出来 / 打出来也没意义"的牌（判据在常驻的 Utils/CardUsability，
            //盗贼自己的跨颜色取牌效果用的是同一条；里面也含"玩家屏蔽的角色"那一闸）。
            List<CardModel> all = [.. pool.GetUnlockedCards(unlockState, multiplayerConstraint)];
            List<CardModel> candidates = [.. all.WhereUsable(owner)];
            excluded += all.Count - candidates.Count;

            foreach (CardRarity rarity in _rarities)
            {
                List<CardModel> ofRarity = [.. candidates.Where(card => card.Rarity == rarity)];
                if (ofRarity.Count == 0) continue;

                //⚠️ 这里**不能**用 `pool.GetUnlockedCards` 之外的东西再筛一遍：
                //   `CanBeGeneratedInCombat` 那类是"战斗内随机生成"的闸，不是奖励池的闸，
                //   拿它筛会误伤本来能正常出现在奖励里的牌。稀有度这一条就是设计稿的全部要求。
                result.Add(ofRarity[StableIndex(seed, pool.Id.Entry, rarity, ofRarity.Count)]);
            }
        }

        _lastExcluded = excluded;

        //防御：理论上不同池不会给出同一张牌，真撞了也只留一份。
        return [.. result.Distinct()];
    }

    // 黑名单（要花辉星 / 要奥斯提在场 / 奇巧 / 点名几张）住在常驻的
    // `Utils/CardUsability` 里 —— 盗贼自己的跨颜色取牌效果也用同一条判据，
    // 所以它**不属于**这块测试功能，删掉 Testing/ 之后那张判据照旧在。

    /// <summary>
    /// 稳定哈希取下标：FNV-1a 64 位（自己实现，不依赖任何引擎 API，两版本通用）。
    /// 输入 = 种子 + 池 id + 稀有度 —— 同一个 run（同一个种子）永远得到同一批牌。
    /// </summary>
    private static int StableIndex(string seed, string poolId, CardRarity rarity, int count)
    {
        string key = $"{seed}|{poolId}|{(int)rarity}";
        const ulong offset = 14695981039346656037UL;
        const ulong prime = 1099511628211UL;

        ulong hash = offset;
        foreach (char ch in key)
        {
            hash ^= ch;
            hash *= prime;
        }

        return (int)(hash % (ulong)count);
    }

    /// <summary>
    /// 丢掉本局已算好的那批（下次查询重算）。
    ///
    /// 触发点：**屏蔽表变化**（玩家在设置里改了勾选 / 收到别人的广播，见 <see cref="StealFilter.Changed"/>）。
    /// 刻意**不清理已经发出去的牌** —— 玩家已经拿到的偷取牌不会凭空消失，只是之后的候选按新设置算
    /// （作者 2026-10-12 确认这是预期行为）。
    /// </summary>
    public static void ForgetDraws()
    {
        _drawnForSeed = null;
        _drawn = [];
    }

    /// <summary>
    /// 订阅屏蔽表变更（幂等）——本局注入缓存据此失效。
    ///
    /// ⓘ 屏蔽表的**开局冻结**（`RunStarted` → `StealFilterSave.Bake`）现在由
    ///   `StealFilterSave.RegisterAll()` 在**模组初始化时**订阅：那件事对常驻的屏蔽判据
    ///   （卡牌侧也用）同样必需，不能依赖本测试模块被第一次使用。见该方法的注释。
    /// </summary>
    private static void Subscribe()
    {
        if (_subscribed) return;
        _subscribed = true;

        try
        {
            StealFilter.Changed += ForgetDraws;
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 【测试】跨池注入兜底订阅失败: {e.Message}");
        }
    }
}
