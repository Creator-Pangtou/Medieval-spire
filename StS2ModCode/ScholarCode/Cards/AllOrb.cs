using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 全能宝珠（All-Purpose Orb）——稀有技能：0 费，（固有）。
/// **守藏**：获得 2 点格挡，所有敌人失去 2 点生命值，随机升级 1 张手牌，
/// 下回合开始时额外抽 1 张牌。（2026-11-29 作者重新设计：法力改为「升级 1 张手牌」。）
///
/// 「失去生命值」走 `Unblockable | Unpowered` 的伤害（不吃力量、不算攻击、无视格挡）；
/// 下回合多抽 1 张挂本体 <see cref="DrawCardsNextTurnPower"/>（可逐次叠加）。
/// 升级添加固有（基础自带保留）。
/// </summary>
public sealed class AllOrb : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars => [new BlockVar(2m, ValueProp.Move)];
    private const int HpLoss = 2;
    private const int ExtraDraw = 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, ScholarKeywords.Hoard];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)
        ]);

    public AllOrb()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);

    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await GainBlockWithCardEnchantAsync(owner.Creature, DynamicVars.Block.BaseValue);

        await CreatureCmd.Damage(
            choiceContext, state.HittableEnemies, HpLoss,
            ValueProp.Unblockable | ValueProp.Unpowered, owner.Creature);

        // 随机升级 1 张手牌（照「进步」的随机升级做法）。
        List<CardModel> candidates = PileType.Hand.GetPile(owner).Cards
            .Where(c => c.IsUpgradable)
            .ToList();
        if (candidates.Count > 0)
        {
            CardModel? card = owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
            if (card is not null)
            {
                CardCmd.Upgrade(card);
            }
        }

        await PowerCmd.Apply<DrawCardsNextTurnPower>(
            choiceContext, owner.Creature, ExtraDraw, owner.Creature, this);
    }
}
