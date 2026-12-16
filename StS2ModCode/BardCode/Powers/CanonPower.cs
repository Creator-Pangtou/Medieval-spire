using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 卡农（Canon）：每个回合开始时，自动打出你**上一回合最后打出的那张落幕牌**的复制品。
///
/// 写法照本体的事件遗物「历史课」（<c>HistoryCourse</c>）——它的钩子是
/// <c>AfterAutoPrePlayPhaseEntered</c>（自动打出阶段之后、正常出牌之前），
/// 查的是 <c>CombatManager.Instance.History.CardPlaysFinished</c> 里
/// <c>HappenedLastPlayerTurn</c> 为真的最后一条记录。
///
/// 三处照抄、一处收窄：
///  · 照抄 <c>HappenedLastPlayerTurn(Owner)</c> ——「上一回合」的判定由本体给，不自己数回合；
///  · 照抄 <c>!IsDupe</c> 过滤 —— 否则自动打出的复制品会被下次再复制一遍，越滚越多；
///  · 照抄 <c>TurnNumber == 1</c> 提前返回 —— 第一回合没有"上一回合"；
///  · 收窄成**带「落幕」关键词的牌**（设计稿的"落幕牌"），历史课是攻击/技能都算。
///
/// **叠层**（<c>PowerStackType.Counter</c>）：层数 = 每回合打出几张复制品。
/// 打第二张卡农就是每回合两张、第三张三张——升级后它只有 0 费，堆起来很快，
/// 这是设计上确认过的强度（一回合能把落幕牌重放好几遍）。
///
/// 复制品由 <c>CreateDupe()</c> 生成，所以**保留原牌当时的升级与附魔状态**，
/// 打完自己消失（不是真的把那张牌移出手牌）。
/// </summary>
public sealed class CanonPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>叠层：层数 = 每回合打出几张复制品。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterAutoPrePlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        //只处理自己（多人时该钩子对每个玩家都会触发一次）。
        if (player != Owner.Player) return;
        if (Owner.Player is not { } owner) return;

        //第一回合没有"上一回合"（历史课同款守卫）。
        if (owner.PlayerCombatState is not { TurnNumber: > 1 }) return;

        CardModel? lastFinale = CombatManager.Instance.History.CardPlaysFinished
            .LastOrDefault(entry =>
                entry.CardPlay.Card.Owner == owner
                && entry.HappenedLastPlayerTurn(owner)
                && !entry.CardPlay.Card.IsDupe
                && MelodyHelper.HasLocalKeyword(entry.CardPlay.Card, BardKeywords.Finale))
            ?.CardPlay.Card;

        if (lastFinale is null) return;

        //层数 = 打出几张。每次都要一张**新的**复制品——同一个实例不能打出两遍。
        //复制品走 BardCard.MakeDupe（两个版本的 CreateDupe 签名不同，差异收在那边）。
        for (int i = 0; i < Amount; i++)
        {
            await AutoPlayEnergySnapshot.PlaySingle(choiceContext, BardCard.MakeDupe(lastFinale, owner));
        }
    }
}
