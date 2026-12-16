using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 独角戏（Solo Act）：每当你打出**乐曲**牌，获得 Amount 点格挡。
///
/// 结构与本体「残影」（<c>AfterimagePower</c>，同样是"每打出一张牌获得格挡"）一致：
/// 覆写 <c>AfterCardPlayed</c> + <c>StackType = Counter</c>（Amount 就是每次给的格挡量，
/// 打两张独角戏等于每次给双倍）。
///
/// 「打出」的口径：手动打出与**自动打出共用同一条路径**——
/// `CardModel.OnPlayWrapper(..., isAutoPlay, ...)`（CardModel.cs:1867）里统一派发
/// `Hook.AfterCardPlayed`。所以乐曲牌被抽到时自动打出**也算数**，
/// 与创作卡"凡打出皆算"的口径一致。
///
/// 判定用的是 <see cref="MelodyHelper.HasLocalKeyword"/>（本地关键词）而不是
/// <c>CanonicalKeywords</c>：被创作贴上去的乐曲是运行期加进本地集合的，
/// 只查常驻关键词会漏掉它们。
///
/// 格挡的 ValueProp 沿用本工程「跌宕起伏」的结论：必须带 <c>Unpowered</c>，
/// 否则敏捷增幅/虚弱衰减/多人缩放会错误地作用到 power 给的格挡上。
/// （本体残影只写 <c>Unpowered</c>，与这里的 <c>Move | Unpowered</c> 对
/// `IsPoweredCardOrMonsterMoveBlock()` 的结果相同——它判的是 `Move &amp;&amp; !Unpowered`。）
/// </summary>
public sealed class SoloActPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>Counter：层数即每次给的格挡量，叠两张等于每次翻倍。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只认自己打出的牌（多人时每名玩家的 power 各自结算）。
        if (cardPlay.Card.Owner.Creature != Owner) return;

        if (!MelodyHelper.HasLocalKeyword(cardPlay.Card, BardKeywords.Melody)) return;

        await CreatureCmd.GainBlock(Owner, Amount, ValueProp.Move | ValueProp.Unpowered, null);
    }
}
