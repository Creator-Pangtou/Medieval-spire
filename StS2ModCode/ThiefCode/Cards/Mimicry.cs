using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 模仿大师（Mimicry）——稀有能力：**选择一张其他颜色的能力牌并打出**
/// （本卡升级后，候选全是已升级版本）。
///
/// ## 打出用 CardCmd.AutoPlay（免费）
/// 本体注释写明它"automatically play a card **for free**"，且**不检查也不扣能量**——
/// 这正是用户拍板的口径（只付模仿大师自己那 1 费）。它也不要求目标牌在手牌里：
/// `card.Pile == null` 时会把牌直接放进结算堆再打出，所以"凭空造的牌直接打出去"是合法用法。
/// 能力牌可以被这样打出：结算完落点是 `PileType.None`（打完即离开战斗，不进弃牌堆）。
///
/// ## 候选池
/// 其他**颜色**的**能力牌**（照 `WingIt` 的口径取其他角色的池，天然不含无色池）。
/// 之后交给 `CardFactory.GetDistinctForCombat` —— 它内部的 `FilterForCombat` 会过掉
/// `CanBeGeneratedInCombat == false` 与 Basic/先古/事件牌，并克隆成属于本玩家的战斗实例。
/// 随机流用 `RunState.Rng.CombatCardGeneration`（与随机应变/千面同一条）。
///
/// ## 三选一
/// `CardSelectCmd.FromChooseACardScreen` **最多只能装 3 张**（超过会抛 `ArgumentException`），
/// 所以候选数固定取 3 且不能更多；UI 也是本体专门为 3 张做的那个「发现」屏。
///
/// ⚠️ **已知风险（未解决）**：候选里如果有依赖**别的角色专属机制**的能力牌
/// （故障机器人的充能球、亡灵缚者的奥斯蒂、君王的星…），在盗贼身上自动打出时可能报错或表现异常。
/// 目前没有加黑名单 —— 等实机撞到再按名单过滤。
/// </summary>
public sealed class Mimicry : ThiefCard
{
    /// <summary>候选张数（本体的三选一屏最多 3 张）。</summary>
    private const int OptionCount = 3;

    public Mimicry()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        List<CardModel> candidates = CardFactory.GetDistinctForCombat(
            Owner,
            Owner.UnlockState.CharacterCardPools
                 .Where(pool => pool != Owner.Character.CardPool)
                 .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
                 .Where(card => card.Type == CardType.Power).WhereUsable(Owner).WhereRewardable(),
            OptionCount,
            Owner.RunState.Rng.CombatCardGeneration).ToList();

        if (candidates.Count == 0)
        {
            //只解锁了盗贼一个角色时会出现。不弹空界面（空列表会让选择屏报 softlock）。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 模仿大师找不到候选卡（其他颜色的能力牌为空？），本场不发生任何变化。");
            return;
        }

        //升级收益：本卡升级后，候选**全部**是已升级版本（与随机应变/千面同一口径）。
        if (IsUpgraded)
        {
            foreach (CardModel candidate in candidates)
            {
                CardCmd.Upgrade(candidate, CardPreviewStyle.None);
            }
        }

        //canSkip: false —— 跳过等于白花 1 费，强制选一张。
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, Owner, canSkip: false);
        if (chosen is null) return;

        await CardCmd.AutoPlay(choiceContext, chosen, null);
    }
}
