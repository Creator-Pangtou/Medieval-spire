using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.StS2ModCode.Character;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 手术钳（Surgical Forceps）——瘟疫医生的**商店**遗物（2026-12-02 作者：由稀有改为商店）。
/// 每经过 **4** 场战斗（2026-12-02 由 6 下调），在战斗结束奖励界面提供一次"移除一张卡牌"的机会。
///
/// 机制完全复刻原版 ForbiddenGrimoirePower（亡灵契约师禁忌魔典卡）：
/// AfterCombatEnd 时 room.AddExtraReward(player, new CardRemovalReward(player))——
/// 奖励界面自动把额外奖励渲染成"移除卡牌"图标（RewardType.RemoveCard），
/// 点击后走游戏原生选牌移除 UI（RewardSynchronizer.DoUnsyncedCardRemoval），
/// 存档/联机（per-player 额外奖励表）全部走游戏原生路径。
///
/// 注意：AfterCombatEnd 只在战斗**胜利**时触发（失败战斗不进入结束流程），
/// 与"经过 4 场战斗"的语义吻合。计数 [SavedProperty] 跨战斗/跨存档保留，
/// 遗物图标上显示当前计数（参考原版 Girya 的模式）。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class SurgicalForceps : StS2Relic
{
    /// <summary>触发阈值：累计胜利多少场后给一次移除奖励。</summary>
    private const int TriggerCount = 4;

    public override RelicRarity Rarity => RelicRarity.Shop;

    // 遗物图标上显示当前累计胜利场数。
    public override bool ShowCounter => true;
    public override int DisplayAmount => StS2Mod_CombatsWon;

    /// <summary>累计胜利场数（满 TriggerCount 触发并清零）。</summary>
    /// 属性名即存档键（SavedProperties.FromInternal 取 item.Name）→ 加 mod 前缀防多 mod 串档。
    [SavedProperty] public int StS2Mod_CombatsWon
    {
        get => _combatsWon;
        set
        {
            _combatsWon = value;
            InvokeDisplayAmountChanged(); // 刷新图标计数
        }
    }

    private int _combatsWon;

    public override async Task AfterCombatEnd(CombatRoom room)
    {
        StS2Mod_CombatsWon++;
        if (StS2Mod_CombatsWon < TriggerCount) return;

        StS2Mod_CombatsWon = 0;
        Flash();
        room.AddExtraReward(Owner, new CardRemovalReward(Owner));
        await Task.CompletedTask;
    }
}
