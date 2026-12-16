using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 趁人之危（Kick When Down）——3 费攻击，普通卡。
/// 造成 15 点伤害；目标每有一种减益就获得 1 点能量（至多 5 点）。
/// **升级改为耗能 2**（2026-12-02 作者口径：不再加伤害）。
/// </summary>
public sealed class KickWhenDown : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(15m, ValueProp.Move),
        //卡面「指向目标时」显示可获得能量：照本体「扯碎」/本模组「手术」的
        //{InCombat:…|} 条件括号 + CalculatedVar（瞄准时引擎会把目标传进 Calculate）。
        new CalculationBaseVar(0m),
        new CalculationExtraVar(1m),
        new CalculatedVar("CalculatedEnergy").WithMultiplier(EnergyFromTarget)
    ];

    public KickWhenDown()
        : base(3, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //目标每有一种减益 → 获得 1 能量（至多 5 点；先算后打，避免倒序杂事）。
        int energy = Math.Min(DebuffTypeCount(target), 5);
        if (energy > 0)
        {
            await PlayerCmd.GainEnergy(energy, Owner);
        }

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：耗能 3 → 2（2026-12-02 作者口径，不再加伤害）。
        EnergyCost.UpgradeBy(-1);
    }

    /// <summary>卡面预览：瞄准目标时按目标当前减益种类数显示可获得能量（无目标显示 0）。</summary>
    private static decimal EnergyFromTarget(CardModel card, Creature? target)
        => target == null ? 0m : Math.Min(DebuffTypeCount(target), 5);

    /// <summary>
    /// 目标身上的**减益种类数**（排除临时型与机制型；与手术/刺入伤口同口径）。
    /// 实战结算与卡面预览共用，保证括号里的数字就是实际获得的能量。
    /// </summary>
    private static int DebuffTypeCount(Creature target)
    {
        try
        {
            return target.Powers
                .Where(p => p.IsDebuff() && !p.IsMechanicDebuff() && p is not ITemporaryPower)
                .Select(p => p.GetType())
                .Distinct()
                .Count();
        }
        catch
        {
            return 0;
        }
    }
}