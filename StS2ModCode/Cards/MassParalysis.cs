using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 群体麻痹（Mass Paralysis）——2 费技能，稀有卡。升级后获得保留。
/// 失去一半当前生命值（向下取整；1 点生命时失去 0 点），击晕所有敌人一回合。
/// </summary>
public sealed class MassParalysis : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Stun)
    ];

    public MassParalysis()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //失去一半当前生命值，向下取整（1 血时失去 0）。
        decimal loss = decimal.Floor(Owner.Creature.CurrentHp / 2m);
        if (loss > 0m)
        {
            CombatFlourish.DrainPulse(Owner.Creature);
            await CreatureCmd.Damage(choiceContext, Owner.Creature, loss,
                ValueProp.Unblockable | ValueProp.Unpowered | ValueProp.Move, this, null);
        }

        //击晕所有存活敌人一回合（与原版吹哨一致：Stun 移动替换机制，敌人意图显示击晕）。
        foreach (Creature enemy in combatState.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive).ToList())
        {
            CombatFlourish.LockPulse(Owner.Creature, enemy);
            await CreatureCmd.Stun(enemy);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留词条。
        AddKeyword(CardKeyword.Retain);
    }
}
