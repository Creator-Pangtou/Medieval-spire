using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 指挥（Conductor）——1 费能力（稀有）。（升级后加上**固有**。）
/// 本场战斗中，你的**琴音**额外具有"抽一张牌"。
///
/// 琴音是本模组的核心循环（鲁特琴每回合发一张、滑弦/律动也发），
/// 指挥把它从"给点活力和韵律"变成"顺便过一张牌"——牌堆转得快，整副牌就活起来了。
///
/// 三处要一起改，缺一个玩家就会看到对不上的东西：
///  1. <see cref="Powers.ConductorPower"/>（开关状态，不可叠加）
///  2. <see cref="LuteNote"/> 的 OnPlay（真正的行为）
///  3. <see cref="Patches.ConductorNoteTextPatch"/>（琴音卡面补的那行"抽一张牌"）
/// 另外这张牌自己挂 <see cref="LuteNote"/> 的悬停，方便玩家看清它影响的是哪张牌。
///
/// 升级获得**固有**（设计稿里的 `（固有）`）：起手就在手牌里，第一回合就能把它铺下去。
/// </summary>
public sealed class Conductor : BardCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public Conductor()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<ConductorPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿里的 `（固有）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
