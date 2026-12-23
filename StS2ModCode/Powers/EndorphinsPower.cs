using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 内啡肽：拥有此 buff 时，你打出的带有**熟练**的牌不再进弃牌堆，而是**洗入抽牌堆**
/// （完美契合置顶，其余由引擎用 RunState.Rng.Shuffle 随机插入）。
///
/// 实现走落点钩子（原版「回弹」ReboundPower 同款）：钩子在卡牌仍处于 Play 堆时调用
/// （比引擎真正移动卡牌早），因此不会出现"先进弃牌堆再跳走"的视觉穿帮，也无需事后搬运。
///
/// beta 分支适配：0.111 起归位 API 从 (PileType, CardPilePosition) 改为
/// CardLocation(player, pileType, position)，故覆写的是 ModifyCardPlayResultLocation
/// （stable 线上是 ModifyCardPlayResultPileTypeAndPosition）。
/// </summary>
public sealed class EndorphinsPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    public override CardLocation ModifyCardPlayResultLocation(
        CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation location)
    {
        //多人：只处理自己打出的牌。
        if (card.Owner.Creature != Owner) return location;

        //只改写"本该进弃牌堆"的落点——能力牌（None）与带消耗词条的牌（Exhaust）天然不受影响。
        if (location.pileType != PileType.Discard) return location;

        //只处理带熟练的牌（原生熟练 + 被「练习」赋予熟练）。
        if (!MasteryHelper.IsMasteryCard(card)) return location;

        location.pileType = PileType.Draw;
        // 单张回洗不经过 PerfectFit.ModifyShuffleOrder。仅对本次回洗复用其置顶规则。
        location.position = card.Enchantment is PerfectFit { Status: EnchantmentStatus.Normal }
            ? CardPilePosition.Top
            : CardPilePosition.Random;
        return location;
    }

    /// <summary>
    /// 改写落点后的可见反馈（原版回弹/怀旧/野性同款）。
    /// 该钩子只对"确实改写了落点"的模型派发（Hook 会逐一比对改前/改后），无需再判一次。
    /// </summary>
    public override Task AfterModifyingCardPlayResultLocation(CardModel card, CardLocation location)
    {
        Flash();
        return Task.CompletedTask;
    }
}
