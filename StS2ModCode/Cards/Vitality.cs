using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 生机勃勃（Vitality）—— 1 费攻击，罕见卡（2026-10-14 作者设计）。
/// 造成 10 点伤害；获得 1 层[再生]，并**触发 1 次再生**；消耗（升级后去掉消耗）。
///
/// ## 「触发 1 次再生」= 手动结算一次再生的回合末效果
/// 原版 `RegenPower` 的结算 = 「回复 **当前层数** 的生命，然后 -1 层」—— 但它在两棵树里
/// **挂的钩子不同名**（0.107.1 是 `AfterSideTurnEnd`、0.111 是 `BeforeSideTurnEndEarly`，
/// 0.111 把再生前移到了弃牌之前），**直接调它的钩子方法两版编译不过**，
/// 所以这里照层数自己结算（与「加速恶化」手动结算中毒/疫病同一做法）：
/// `CreatureCmd.Heal(自己, 当前层数)` + `PowerCmd.Decrement`。
/// ⚠️ 走 `CreatureCmd.Heal`（带治疗动画、过治疗修正钩子），别直接改生命。
/// ⓘ 少了原版那一下 power 图标闪光（`PowerModel.Flash` 是 protected，卡里够不着）；不影响结算。
///
/// ## 次序（按卡面文字，一行一步）
/// 造成伤害 → `Apply&lt;RegenPower&gt;`（+1 层）→ 触发一次。所以触发时用的是**加过之后的层数**：
/// 原本 R 层时回复 R+1 点生命、层数回到 R（净回血 R+1、层数不变）；原本没有再生时
/// 是「回 1 点血、层数归零」，`GetPower` 取不到实例就静默跳过那一步。
///
/// ⓘ 施加对象是**自己（玩家）**，不涉及多人模式下"给敌人的状态层数会被自动缩放"那件事
/// （见 <see cref="Patches.PowerMultiplayerScaling"/> 的注释）。
/// </summary>
public sealed class Vitality : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new PowerVar<RegenPower>(1m)
    ];

    /// <summary>消耗；升级后去掉（见 <see cref="OnUpgrade"/>）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>描述里提到「再生」→ 挂 power hover（power 不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public Vitality()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //① 造成 10 点伤害（不随升级变化）。
        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //② 获得 1 层再生。对象是自己 —— 玩家身上不存在多人缩放，直接 Apply。
        await PowerCmd.Apply<RegenPower>(choiceContext, Owner.Creature,
            DynamicVars["RegenPower"].BaseValue, Owner.Creature, this);

        //③ 触发 1 次再生：回复「当前层数」的生命，然后 -1 层（复刻 RegenPower 的结算本体）。
        if (Owner.Creature.GetPower<RegenPower>() is { } regen && regen.Amount > 0)
        {
            await CreatureCmd.Heal(Owner.Creature, regen.Amount);
            await PowerCmd.Decrement(regen);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：去掉「消耗」（伤害与再生层数都不变）。
        RemoveKeyword(CardKeyword.Exhaust);
    }
}
