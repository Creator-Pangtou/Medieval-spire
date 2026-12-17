using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 虚弱光环（Weakening Aura）——罕见技能：1（0）费，光环、消耗。
/// 光环效果：给予所有敌人 1 层虚弱。升级只降费用（1 → 0）。
/// 稀有度与「振奋光环」互换（普通 ↔ 罕见）。
/// </summary>
public sealed class WeakeningAura : PaladinAuraCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [PaladinKeywords.Aura, CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>()
    ];

    public WeakeningAura()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AllEnemies)
    {
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    public override async Task TriggerAura(PlayerChoiceContext choiceContext)
    {
        IReadOnlyList<Creature> enemies = HittableEnemies;
        if (enemies.Count == 0) return;

        //光环的回合开始触发不是"打出"：cardSource 传 null（见 MagicStone 守藏同款注释）。
        await PowerCmd.Apply<WeakPower>(
            choiceContext, enemies, 1m, Owner.Creature, null);
    }
}
