using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 炼制（Concoct）——1 费攻击，普通卡（2026-12-02 作者重做）。
/// 造成 8（10）点伤害。将自身至多 2（3）层虚弱转化为等层数的力量。
///
/// 「转化」= 先扣自身等量 Weak 层数（没有虚弱时不生效、最多扣到 0，
/// 照「补充魔力」失去枯竭的写法），再获得同层数 Strength。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.111/0.113/0.114 本体都有 Models.Cards.Concoct）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-CONCOCT
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-CONCOCT")]
public sealed class PlagueConcoct : StS2Card
{
    private const string _convertKey = "Convert";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(8m, ValueProp.Move),
        new DynamicVar(_convertKey, 2m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public PlagueConcoct()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner is not { } owner) return;

        //转化：自身至多 N 层虚弱 → 等层数力量（没有虚弱时不生效、最多扣到 0）。
        decimal want = DynamicVars[_convertKey].BaseValue;
        if (want <= 0m) return;
        if (owner.Creature.GetPower<WeakPower>() is not { Amount: > 0 } weak) return;

        decimal take = Math.Min(want, weak.Amount);
        if (take <= 0m) return;

        await PowerCmd.Apply<WeakPower>(choiceContext, owner.Creature, -take, owner.Creature, this);
        await PowerCmd.Apply<StrengthPower>(choiceContext, owner.Creature, take, owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 8→10；转化上限 2→3。
        DynamicVars.Damage.UpgradeValueBy(2m);
        DynamicVars[_convertKey].UpgradeValueBy(1m);
    }
}
