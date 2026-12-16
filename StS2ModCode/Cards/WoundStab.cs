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
/// 刺入伤口（Wound Stab）——1 费攻击，稀有卡。
/// 造成 10 点伤害；目标身上每有一层减益，这张牌就额外造成 1 点伤害（按减益总层数计算）。
/// **升级后获得保留**（2026-12-02 作者改版：基础伤害 6(9) → 10，升级不再加伤害）。
/// 怪物自带的机制型减益（骇鳗·尖叫、仪式兽·横冲直撞）不计——它们的层数是 HP 阈值参数。
/// </summary>
public sealed class WoundStab : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(10m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move).WithMultiplier(BonusDamage),
    ];

    public WoundStab()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    private static decimal BonusDamage(CardModel card, Creature? target)
    {
        if (target == null) return 0;
        try
        {
            //层数走 PowerExtensions.DebuffStacks：负数力量/敏捷按绝对值算（-3 计 3 层，而不是 -3）。
            //排除临时减益：延缓类减益由「wrapper + 镜像内层力量」两半组成，都算会翻倍。
            //排除遭遇战机制型减益：尖叫(70)、横冲直撞(150) 的层数是 HP 阈值而不是状态层数，算进来会凭空多打。
            return target.Powers.Where(p => p.IsDebuff() && !p.IsMechanicDebuff() && p is not ITemporaryPower)
                .Sum(p => p.DebuffStacks());
        }
        catch
        {
            //个别 power 状态异常时按 0 计算，不破坏预览/结算。
            return 0;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.CalculatedDamage).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        //升级：添加保留（2026-12-02 作者口径：基础伤害固定 10，升级不再加伤害）。
        AddKeyword(CardKeyword.Retain);
    }
}