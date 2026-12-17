using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

using MedievalSpire.CardEffects;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 豪赌（All In）——稀有技能：**保留**、**消耗**；将所有手牌**变化**为其他颜色的卡牌
/// （本卡升级后，变出来的全是已升级版本）。
///
/// ## 一次性批量变化，别逐张 Transform
/// 用 `CardTransformation(原牌, 替换牌)` 建一批，然后**一次** `CardCmd.Transform(transformations, rng)`：
/// 批量版会把替换牌放回**各自原本所在的索引**、只跑一遍统一的特效与钩子链。
/// 逐张调用会打乱这个语义（vanilla 的同类范本是遗物「潘多拉之盒」`PandorasBox`，
/// 战斗内的同类场景是 `EntropyPower`）。因为每张都已带 Replacement，批量调用的 `rng` 可以传 null。
///
/// ## 候选池
/// 其他**颜色**的卡（照 `WingIt` 的口径：`CharacterCardPools` 去掉自己那一池，天然不含无色池）。
/// 稀有度按用户拍板取**普通/罕见/稀有混合** —— 手动过滤 `CardRarity` 三档，
/// 等价于引擎 `CardFactory.GetFilteredTransformationOptions` 的行为
/// （它也只留 Common/Uncommon/Rare，并额外排除与原牌同 Id 的牌 —— 那个排除我们也照做）。
/// 这样也天然挡掉了挂职业池的 Token/状态/诅咒牌。
///
/// ## 升级版
/// 因为替换牌是**我们自己造**的（为了能在变身前就把它升级），所以要自己走 `CreateCard` +
/// `CardCmd.Upgrade`，而不是把 options 丢给引擎让它现场抽。
///
/// RNG 用 `RunState.Rng.CombatCardSelection`（战斗内随机选牌/变形的标准流，与 `EntropyPower` 同款）——
/// 多人 lockstep 下自己 `new Random()` 会让两端分叉。
/// </summary>
public sealed class AllIn : ThiefCard
{
    /// <summary>保留 + 消耗（设计稿）。内置关键词由引擎自动排布，卡面文案里不用手写。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust];

    public AllIn()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //手牌快照。不可变化（Eternal 之类）的牌必须先滤掉 —— 硬塞进 Transform 会让它抛异常。
        List<CardModel> hand = [.. PileType.Hand.GetPile(Owner).Cards.Where(card => card.IsTransformable)];
        if (hand.Count == 0) return;

        List<CardModel> options = Owner.UnlockState.CharacterCardPools
            .Where(pool => pool != Owner.Character.CardPool)
            .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(card => card.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare
                           && card.CanBeGeneratedInCombat)
            .WhereUsable(Owner).Distinct()
            .ToList();

        if (options.Count == 0)
        {
            //其他角色都没解锁时会出现（或对手牌来说池子被过滤空了）。不弹空界面，本场这张牌就当白板。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 豪赌找不到候选卡（其他颜色的卡池为空？），本场不发生任何变化。");
            return;
        }

        Rng rng = Owner.RunState.Rng.CombatCardSelection;

        List<CardTransformation> transformations = [];
        List<CardModel> originals = [];
        foreach (CardModel card in hand)
        {
            //引擎的过滤里也有这一条：变化不会变出和原牌同 Id 的牌。
            List<CardModel> pool = [.. options.Where(option => option.Id != card.Id)];
            if (pool.Count == 0) continue;

            CardModel replacement = combatState.CreateCard(pool.TakeRandom(1, rng).First(), Owner);
            if (IsUpgraded) CardCmd.Upgrade(replacement, CardPreviewStyle.None);

            transformations.Add(new CardTransformation(card, replacement));
            originals.Add(card);
        }

        if (transformations.Count == 0) return;

        await CombatFlourish.Shuffle(originals);
        await CardCmd.Transform(transformations, null, CardPreviewStyle.None);
    }
}
