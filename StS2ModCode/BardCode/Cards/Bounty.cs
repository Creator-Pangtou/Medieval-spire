using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 犒赏（Bounty）——2 费攻击（稀有）。消耗。
/// 造成 0 点伤害（单段）。若这张牌**击杀了敌人**，战斗结束后额外获得一个普通遗物奖励
/// （升级后不限品质）。
///
/// 骨架照抄本体「狩猎」（<c>TheHunt</c>）——那也是"斩杀就给额外奖励"：
///  · 奖励不是立刻发的，而是挂到当前战斗房上：<c>CombatRoom.AddExtraReward</c>，
///    由战斗结算流程在结束后与常规奖励一起弹出；
///  · 判定用攻击结果里的 <c>DamageResult.WasTargetKilled</c>，
///    所以"这张牌的伤害造成的击杀"才算（设计上确认过）；
///  · 动手前先问目标身上的 power 允不允许"死亡触发斩杀类效果"
///    （<c>ShouldOwnerDeathTriggerFatal</c>）——本体有保命类 power 会让这一下不算数。
///
/// 基础伤害是 **0**：这张牌自己打不死任何东西，只能靠力量/活力/虚弱之类的加成
/// 把实际伤害顶上去，才可能真的拿到斩杀。所以它本质是"把斩杀判定借给一套增益"的牌。
/// 加成照常走引擎的伤害管线（卡面显示的是加完之后的实际伤害）。
/// </summary>
public sealed class Bounty : BardCard
{
    public override bool CanBeGeneratedInCombat => false;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(0m, ValueProp.Move)
    ];

    /// <summary>描述里提到"斩杀"，挂本体那个骷髅头提示（狩猎也挂了它）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Fatal)
    ];

    public Bounty()
        : base(2, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (cardPlay.Target is not { } target) return;
        if (CombatState?.RunState.CurrentRoom is not CombatRoom combatRoom) return;

        //先问目标允不允许：有保命类 power 时这一下不算斩杀。
        bool fatalAllowed = target.Powers.All(power => power.ShouldOwnerDeathTriggerFatal());

        AttackCommand attack = await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (!fatalAllowed) return;
        if (!attack.Results.SelectMany(results => results).Any(result => result.WasTargetKilled)) return;

        combatRoom.AddExtraReward(owner, IsUpgraded
            ? new RelicReward(owner)
            : EngineCompat.CreateRelicReward(RelicRarity.Common, owner));
    }

    /// <summary>
    /// 升级只改奖励品质（普通 → 不限），数值全都不变——所以这里什么都不做。
    /// 卡面描述靠 <c>{IfUpgraded:show:...|...}</c> 显示差异。
    /// </summary>
    protected override void OnUpgrade()
    {
    }
}
