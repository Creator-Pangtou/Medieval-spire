using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 寸断（Staccato）——0 费攻击（罕见）。
/// 给予 2（4）层**污染**。造成 4 点伤害。
///
/// 「污染」是本体已有的状态（<c>TaintedPower</c>，中文名就写作「污染」）：
/// 中招的敌人被**强化攻击**打中时多受 Amount 点伤害，敌人回合结束时自己消失。
///
/// 【顺序是刻意的】设计稿写的是"给予污染，再造成伤害"——**先施加、后结算伤害**。
/// 于是这一下 4 点伤害本身就会吃到刚贴上去的污染加成（4 + 2 = 6），
/// 0 费换来一发 6 点的爆发。顺序反过来就只有 4 点，差别很大，别随手调换。
///
/// 名字是"断奏"：一个个音断开、短促有力——0 费、一次性的小爆发，正是这个手感。
/// </summary>
public sealed class Staccato : BardCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<TaintedPower>(2m),
        new DamageVar(4m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<TaintedPower>()
    ];

    public Staccato()
        : base(0, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //① 先施加污染——这样下面的伤害就能吃到它的加成（见类注释里的顺序说明）。
        await PowerCmd.Apply<TaintedPower>(choiceContext, target,
            DynamicVars["TaintedPower"].BaseValue, Owner.Creature, this);

        //② 再结算伤害。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>升级：污染 2 → 4（伤害固定 4 点不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars["TaintedPower"].UpgradeValueBy(2m);
    }
}
