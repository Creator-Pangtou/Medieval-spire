using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.BardCode.Utils;

/// <summary>
/// 「把生成的牌塞进牌堆 + 放飞牌动画」的**唯一写法**——凡是往**抽牌堆 / 弃牌堆**加生成牌都走这里。
///
/// 【为什么必须成对写 Add + PreviewCardPileAdd】
///  · <c>AddGeneratedCardToCombat</c> 只把牌放进牌堆、**不产生任何视觉**：生成的牌没有桌面节点
///    （引擎 Add 内部只对"从别的牌堆挪过来"的牌建节点），于是没有预览时牌会"凭空出现"；
///  · **牌堆计数器**（顶栏牌堆按钮的 OnPileContentsChanged）订阅的是引擎在**飞牌动画落地那一刻**
///    广播的 <c>CardAddFinished</c>（NCardFlyVfx 的两个分支里），所以动画不放、数字也不涨。
///
/// 【为什么后面还要 Cmd.Wait】
/// 预览只是"起一段 tween"。不等它落地就继续做别的动作（例如紧接着抽牌、或回合开始继续推进），
/// 会把还没飞完的预览顶掉——现象同样是"没动画 + 数字不涨"。本工程为此踩过三次
/// （加花 / 灵感药水 / 灵感与羽毛笔），所以收成这里一份。
/// <c>Cmd.Wait</c> 走本地 SceneTreeTimer、且 FastMode=Instant 时直接跳过 → 不影响多人确定性、
/// 也不会拖慢开了极速的玩家。
///
/// 【手牌不走这里】入手牌有自己的入场动画，本体 <c>AddToCombatAndPreview</c> 对 Hand 也只是
/// 一句 <c>Cmd.Wait(0.1f)</c> 就返回。
/// </summary>
internal static class CardPileFx
{
    /// <param name="previewTime">预览牌停留多久才起飞（秒）。回合开始这种**每回合都触发**的场合调短些。</param>
    /// <param name="wait">等动画落地的时长（秒），要 ≥ previewTime + 一点点，否则动画会被后续动作顶掉。</param>
    public static async Task AddGeneratedWithPreview(IEnumerable<CardModel> cards, PileType pile, Player owner,
        CardPilePosition position = CardPilePosition.Bottom, float previewTime = 1f, float wait = 1.8f)
    {
        CardCmd.PreviewCardPileAdd(
            await CardPileCmd.AddGeneratedCardsToCombat(cards, pile, owner, position), previewTime);

        await Cmd.Wait(wait);
    }

    /// <summary>单张的重载（转调批量版，保持两处口径完全一致）。</summary>
    public static Task AddGeneratedWithPreview(CardModel card, PileType pile, Player owner,
        CardPilePosition position = CardPilePosition.Bottom, float previewTime = 1f, float wait = 1.8f)
        => AddGeneratedWithPreview([card], pile, owner, position, previewTime, wait);
}
