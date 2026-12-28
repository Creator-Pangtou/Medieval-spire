using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Cards;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 复发（Relapse）：下个回合开始时，将等同层数的随机牌加入手牌。
/// 由「刮骨疗毒」打出时施加，层数 = 消耗的手牌数；同回合多次打出会累加
/// （引擎默认的同名 power 合并：InstanceType 为 None → 加到同一实例上）。
///
/// 触发时机用 AfterPlayerTurnStart（在抽牌之后触发）配 AmountOnTurnStart 守卫：
/// 前者保证是"下回合开始"，后者保证只有"上回合就挂着"的层数才结算。
/// </summary>
public sealed class RelapsePower : StS2Power
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player) return;
        //只在"上回合就挂着"时触发——当回合刚施加的层数不参与本次结算。
        if (AmountOnTurnStart == 0) return;
        if (Owner.Player is not { } owner) return;

        //抽牌池：角色卡池里排除基础卡组牌（打击/防御/阴狠/猛毒…）与衍生牌（伤药等 Token）。
        //CardFactory 自身已滤掉 Basic/Ancient/Event，这里显式再滤一遍 Basic（双保险）并补上 Token。
        //另排除两张自带永久收益的稀有牌：收集组织（最大生命值）、
        //意外发现（药水槽位+药水，且自带"从卡组移除"——随机生成的副本没有卡组可移除）。
        var pool = owner.Character.CardPool
            .GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint)
            .Where(c => c.Rarity != CardRarity.Basic
                     && c.Rarity != CardRarity.Token
                     && c.Rarity != CardRarity.Ancient
                     && c.Rarity != CardRarity.Event
                     && c is not TissueCollection
                     && c is not UnexpectedFinding);

        //恒为普通牌（不升级）；允许重复（同原版添柴）。随机流走 CombatCardGeneration 保证多人确定性。
        CardModel[] cards = CardFactory.GetForCombat(owner, MedievalCardPool.InStableOrder(pool),
            Amount, owner.RunState.Rng.CombatCardGeneration).ToArray();

        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, owner);
        await PowerCmd.Remove(this);
    }
}
