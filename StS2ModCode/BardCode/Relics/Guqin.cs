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
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Character;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 古琴（Guqin）——鲁特琴的升级版（Rare）。
/// 在你的回合开始时，将一张**升级过的**「琴音」置入手牌。
///
/// 与 <see cref="Lute"/> 唯一的区别就是产出的牌带着升级（`CardCmd.Upgrade`），
/// 所以琴音给的是 3 层活力与韵律而不是 2 层。
/// 造牌 + 升级的写法照「灵感」——对刚 CreateCard 出来、还没进任何牌堆的牌调用
/// <c>CardCmd.Upgrade</c> 是安全的（它内部的升级预览只在牌位于牌堆 Deck 时才跑）。
///
/// 它**不是一件能直接拿到的遗物**：稀有度是 Starter，跟鲁特琴一样不进任何奖励池、
/// 也不挂在角色的 StartingRelics 上。获得途径只有一条——**「欧洛巴斯的触碰」**
/// （本体的先古遗物，效果是把初始遗物升级成对应的强化版）。
///
/// ⚠️ 本体的升级映射表是**写死的**（燃烧之血→黑血、蛇之戒→龙之戒…，查不到就给
/// 通用的 Circlet 兜底），鲁特琴不在表里。所以必须由
/// <see cref="Patches.OrobasLuteUpgradePatch"/> 往那张表里补一条「鲁特琴 → 古琴」，
/// 否则玩家拿到那件先古遗物时只会得到一个 Circlet。
///
/// 注意 Relic 的 Owner 是 Player（Power 的 Owner 才是 Creature），过滤写法不同。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class Guqin : BardRelic
{
    /// <summary>描述里提到「琴音」，挂它的卡牌悬停——古琴发的是**升级过的**琴音，所以传 true 显示升级版。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>(true)
    ];

    public override RelicRarity Rarity => RelicRarity.Starter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        //只处理自己（多人时该钩子对每个玩家都会触发一次）。
        if (player != Owner) return;

        if (Owner.Creature.CombatState is not { } combatState) return;

        Flash();

        List<CardModel> cards = [combatState.CreateCard<LuteNote>(Owner)];
        CardCmd.Upgrade(cards[0], CardPreviewStyle.None);

        await CardPileCmd.AddGeneratedCardsToCombat(cards, PileType.Hand, Owner);
    }
}
