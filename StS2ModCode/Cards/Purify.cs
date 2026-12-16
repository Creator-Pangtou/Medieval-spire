using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 净除（Purify）——0 费技能，稀有卡。升级后获得保留。
/// 自身所有减益效果减少 10 层，获得 3 层再生。消耗。
/// </summary>
public sealed class Purify : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public Purify()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //所有减益（含临时型——如延缓的减力）各减少 10 层；减到 0 的自动移除。
        //层数口径走 PowerExtensions：负数力量/敏捷按绝对值朝 0 递减（-3 → 0，而不是 -13）；
        //临时减益也不会被推成负数（否则延缓的镜像钩子会反向补出力量）。
        List<PowerModel> debuffs = Owner.Creature.Powers
            .Where(p => p.IsDebuff())
            .ToList();

        //延缓类临时减益的镜像层（内层力量/敏捷）不单独处理——wrapper 的镜像钩子会同步它，
        //两半各减 10 层会让 wrapper 空转而凭空返还属性。
        HashSet<Type> mirroredTypes = Owner.Creature.MirroredStatTypes();

        foreach (PowerModel debuff in debuffs)
        {
            //前一项的处理可能已经改动了这一项：被镜像钩子移除、或被抬回正数（重新变回增益）。
            if (!Owner.Creature.Powers.Contains(debuff)) continue;
            if (!debuff.IsDebuff()) continue;
            if (mirroredTypes.Contains(debuff.GetType())) continue;

            await PowerCmd.ModifyAmount(choiceContext, debuff, debuff.ReductionDelta(10m), Owner.Creature, this);
        }

        //获得 3 层再生。
        await PowerCmd.Apply<RegenPower>(choiceContext, Owner.Creature, 3m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：获得保留词条。
        AddKeyword(CardKeyword.Retain);
    }
}
