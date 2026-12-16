using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 骑士之心（Knight's Heart）——罕见技能：2 费。
/// 获得 12（16）点格挡；抽 1 张牌；如果你的**牌组**中有誓言牌，获得 1 点能量。
/// 牌组里有誓言牌时这张牌在手牌中**金色高亮**（<see cref="ShouldGlowGoldInternal"/>）。
///
/// 誓言牌判定用 <see cref="IVowCard"/>：卡池誓言牌 + 未竟之路及其全部衍生牌都实现它；
/// 「神圣之躯」「堕落之魂」是普通 <see cref="PaladinCard"/>、**没有**实现 IVowCard，
/// 天然被排除在外（正合设计稿）。查的是 `Owner.Deck`（运行期牌组，不是战斗克隆）。
/// </summary>
public sealed class KnightsHeart : PaladinCard
{
    /// <summary>卡面描述里提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    /// <summary>
    /// 牌组里有誓言牌时手牌金色高亮（本体 `ShouldGlowGold` 机制）——提示这张牌现在会额外给能量。
    /// 典范模型（图鉴/奖励）没有 Owner，保持不高亮。
    /// </summary>
    protected override bool ShouldGlowGoldInternal
        => !IsCanonical && Owner is { } owner && owner.Deck.Cards.Any(card => card is IVowCard);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(12m, ValueProp.Move),
        new EnergyVar(1)
    ];

    public KnightsHeart()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        await CardPileCmd.Draw(choiceContext, 1, Owner);

        if (Owner.Deck.Cards.Any(card => card is IVowCard))
        {
            await PlayerCmd.GainEnergy(DynamicVars.Energy.BaseValue, Owner);
        }
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(4m);
}
