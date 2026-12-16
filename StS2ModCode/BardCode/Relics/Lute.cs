using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Character;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 鲁特琴（Lute）——吟游诗人的初始遗物（Starter）。
/// 在你的回合开始时，将一张「琴音」置入手牌。
///
/// Starter 稀有度的遗物**不会进任何奖励桶**，必须由角色 Bard.StartingRelics 显式挂载。
/// 注意 Relic 的 Owner 是 Player（Power 的 Owner 才是 Creature），过滤写法不同，混了会静默失效。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class Lute : BardRelic
{
    /// <summary>描述里提到「琴音」，挂它的卡牌悬停。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        //只处理自己（多人时该钩子对每个玩家都会触发一次）。
        if (player != Owner) return;

        if (Owner.Creature.CombatState is not { } combatState) return;

        Flash();

        List<CardModel> cards = [combatState.CreateCard<LuteNote>(Owner)];
        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, Owner);
    }
}
