using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.ThiefCode.Character;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 黑手套（Black Glove）—— 盗贼专属**商店**遗物（`RelicRarity.Shop`：只在商店卖，不进战利品/宝箱）。
/// 拾起时，**当前这一家商店里陈列着**的**其他遗物**售价变为 0（后续商店、以及**补货补进来的新遗物**都不受影响）。
///
/// ## 钩子照本体会员卡 / 快递员
/// `RelicModel.ModifyMerchantPrice(Player player, MerchantEntry entry, decimal originalPrice)` ——
/// 本体「会员卡」（`MembershipCard`，五折）与「快递员」（`TheCourier`，八折）用的就是它。
/// 已对照 `refs/default-v0.107.1` 与 `refs/beta-v0.111.0` 双快照：**两版本签名一致，不需要 #if BETA** ✓。
///
/// ## 五条判据
/// 前三条逐条照会员卡：
///  ① `player != Owner` → 原价（这条钩子会被"为别人算价"调用，别改错人）；
///  ② **`!LocalContext.IsMe(Owner)` → 原价** —— 商店价格是**各客户端本地算**的，
///     本体刻意只让"货主那一端"打折（照抄，别省：省了会让两端算出不同价格）；
///  ③ 只改**遗物条目**（`MerchantRelicEntry`）：卡牌 / 药水 / 删牌服务一律不动 ——
///     这就是描述里"**其他遗物**"的落点。
///  ④ **只对"拾起它的那一家商店"生效**（`RunState.TotalFloor == FloorAddedToDeck`）——
///     一个楼层只有一个房间，所以"同层"就是"同一家店"；
///  ⑤ **只对"拾起时店里已陈列的那些遗物"生效**（`StS2Mod_FreeShopRelics` 快照，见下）。
///
/// ## 为什么必须有 ⑤：否则会跟本体的**送货员**（TheCourier）配出无限免费
/// 送货员有 `ShouldRefillMerchantEntry` → 每买走一件，`MerchantRelicEntry.RestockAfterPurchase`
/// 就**往同一个格子里补一件新遗物**。若按"这家店的遗物一律 0 元"来做，补进来的也是 0 元 →
/// **免费买→补货→再免费**，能在同一家店里刷到遗物袋空。
/// 快照取的是**拾起那一刻**（`AfterObtained`，此时被买的这件还没 `ClearAfterPurchase`）
/// 三个遗物格子上的 `Model.Id.Entry`：
///  · 补货补进来的模型必然不在快照里 → 原价 ✓（被买走的那件已被 `RelicCmd.Obtain` 移出遗物袋、
///    还在陈列的会被 `RestockAfterPurchase` 的 blacklist 挡住 → 补货永远撞不上快照里的名字 ✓）；
///  · 快照写进 `[SavedProperty]`（string 在引擎白名单里）→ 店里存档读档回来照样认。
///
/// ## ⑥ 买走一件就从快照里划掉（`AfterItemPurchased`）
/// 「按 entry 快照」默认补货会换一件新遗物，所以撞不上；但**原位刷新的货架**不是这样：
/// 海克斯大乱斗的随机锻造器（`RandomForgeShopRelic`）买走后 `ClearAfterPurchase` / `RestockAfterPurchase`
/// 都被压制，同一个 `MerchantRelicEntry` 留在原地卖下一件，`Model.Id.Entry` 永远不变 →
/// 只按 entry 判断会**永远 0 元、无限免费**。
/// 因此在 `AfterItemPurchased` 里把刚买走那件的 entry 从快照串里删掉：
/// 已陈列的那件照样免费一次，刷新出来的下一件恢复原价。普通遗物不受影响
/// （无送货员时 entry 已清空 → 跳过；有送货员时换的是新 entry，本来也不在快照里）。
///
/// ⚠️ 图标按 entry 推导（`black_glove.png` / `_outline.png` / `big/`），已落地（2026-10-13）。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class BlackGlove : ThiefRelic
{
    private string _freeShopRelics = "";

    /// <summary>商店专属（只刷在商店；图鉴自动归"商店遗物"栏）。</summary>
    public override RelicRarity Rarity => RelicRarity.Shop;

    /// <summary>
    /// 拾起时店里陈列的遗物（`Id.Entry`，`|` 分隔；空串 = 没快照 → 一律原价）。
    /// 必须是属性 + string（引擎 `[SavedProperty]` 白名单：int/int[]/枚举/ModelId/bool/string/…），
    /// 属性名带 mod 前缀防多模组串档（见「注射器」记的两条硬约束）。
    /// </summary>
    [SavedProperty]
    public string StS2Mod_FreeShopRelics
    {
        get => _freeShopRelics;
        set
        {
            AssertMutable();
            _freeShopRelics = value ?? "";
        }
    }

    /// <summary>拾起那一刻给"店里这件遗物"拍快照（判据 ⑤ 的数据来源）。</summary>
    public override Task AfterObtained()
    {
        StS2Mod_FreeShopRelics = SnapshotShopRelics();
        return Task.CompletedTask;
    }

    /// <summary>
    /// 判据 ⑥：买走一件就从快照里划掉，原位刷新的货架（海克斯随机锻造器）因此只免费第一件。
    /// 本钩子跑在 `ClearAfterPurchase` / `RestockAfterPurchase` 之后、`PurchaseCompleted` 之前，
    /// Hextech 的刷新逻辑会在 `PurchaseCompleted` 时重算价格，所以最终显示的是原价。
    /// </summary>
    public override Task AfterItemPurchased(Player player, MerchantEntry itemPurchased, int goldSpent)
    {
        if (player != Owner) return Task.CompletedTask;
        if (itemPurchased is not MerchantRelicEntry relicEntry) return Task.CompletedTask;
        if (relicEntry.Model is not { } model) return Task.CompletedTask;

        RemoveFromSnapshot(model.Id.Entry);
        return Task.CompletedTask;
    }

    public override decimal ModifyMerchantPrice(Player player, MerchantEntry entry, decimal originalPrice)
    {
        if (player != Owner) return originalPrice;
        if (!LocalContext.IsMe(Owner)) return originalPrice;
        if (entry is not MerchantRelicEntry relicEntry) return originalPrice;

        //④ 只对拾起它的那一家商店生效（同层 == 同一家店）。
        if (Owner.RunState.TotalFloor != FloorAddedToDeck) return originalPrice;

        //⑤ 只对拾起时已陈列的那几件生效（补货进来的 → 原价，堵住送货员的无限免费）。
        if (relicEntry.Model is not { } model) return originalPrice;
        return IsInSnapshot(model.Id.Entry) ? 0m : originalPrice;
    }

    /// <summary>快照里有没有这个 entry（`_freeShopRelics` 是 `|` 分隔的小串，逐段比即可）。</summary>
    private bool IsInSnapshot(string entry)
    {
        if (_freeShopRelics.Length == 0) return false;

        foreach (string part in _freeShopRelics.Split('|'))
        {
            if (part == entry) return true;
        }

        return false;
    }

    /// <summary>把刚买走的那件从快照里划掉（判据 ⑥）。</summary>
    private void RemoveFromSnapshot(string entry)
    {
        if (_freeShopRelics.Length == 0) return;

        string[] parts = _freeShopRelics.Split('|');
        if (!parts.Contains(entry)) return;

        StS2Mod_FreeShopRelics = string.Join("|", parts.Where(part => part != entry));
    }

    /// <summary>
    /// 取"自己这个玩家"的商店货架（多人下每人一份 `MerchantInventory`，按 `GetPlayerSlotIndex` 取），
    /// 把三个遗物格子里**当前陈列**的遗物 entry 拼成快照。不在商店里拾起 → 空串（不生效）。
    /// </summary>
    private string SnapshotShopRelics()
    {
        if (Owner.RunState.CurrentRoom is not MerchantRoom room) return "";

        return EngineCompat.SnapshotShopRelicEntries(Owner, room);
    }
}
