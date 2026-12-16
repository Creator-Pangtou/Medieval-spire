using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Patches.Features;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Utils;

using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 加深（Deepen）——2（1）费技能，罕见卡。
/// 将目标身上所有减益的层数翻倍。消耗。可对任意目标（含自己）使用。
/// 负数力量/敏捷按绝对值口径翻倍，延缓类临时减益由 wrapper 一侧统一翻倍（镜像层跳过）。
/// 怪物自带的机制型减益（骇鳗·尖叫、仪式兽·横冲直撞）不翻倍——它们的层数是 HP 阈值参数。
/// </summary>
public sealed class Deepen : StS2Card
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust, PlagueDoctorKeywords.Anyone];

    public Deepen()
        : base(2, CardType.Skill, CardRarity.Uncommon, CustomTargetType.Anyone)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //任意目标卡：目标丢失时兜底自动选第一个敌人（同猛毒，2026-12-06）。
        if (ResolveAnyoneTarget(cardPlay.Target, "加深") is not { } target) return;

        await SafeAnim.Trigger(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //目标身上的减益快照（负数力量/敏捷按当前层数口径算减益）。
        //机制型减益不翻倍：尖叫(70)、横冲直撞(150) 的层数是 HP 阈值，翻倍等于把机制阈值抬到打不到的地方。
        List<PowerModel> debuffs = target.Powers
            .Where(p => p.IsDebuff() && !p.IsMechanicDebuff())
            .ToList();

        //延缓类临时减益的镜像层（内层力量/敏捷）不单独翻倍——wrapper 的镜像钩子会同步它；
        //两半各翻一次会让 wrapper 与内层脱节，回合末返还属性时凭空多出力量/敏捷。
        HashSet<Type> mirroredTypes = target.MirroredStatTypes();

        //每个减益层数翻倍（直接修改该 power 的层数）。
        foreach (PowerModel power in debuffs)
        {
            //前一项的处理可能已经改动了这一项：被镜像钩子移除、或被抬回正数（重新变回增益）。
            if (!target.Powers.Contains(power)) continue;
            if (!power.IsDebuff()) continue;
            if (mirroredTypes.Contains(power.GetType())) continue;

            await PowerCmd.ModifyAmount(choiceContext, power, power.Amount, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：费用 2→1。
        EnergyCost.UpgradeBy(-1);
    }
}