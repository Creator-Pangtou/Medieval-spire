using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 休止符（Requiem）——0 费攻击（稀有）。
/// 对所有敌人造成 3 点伤害 1 次（升级后 2 次）。
/// **每当触发落幕时，将此牌置入手牌。**
///
/// 回手靠覆写基类的 <see cref="BardCard.OnMelodyTriggered"/>——它由
/// MelodyHelper.BroadcastMelodyTriggered 在任意卡触发升调/降调/落幕时广播调用。
/// 所以休止符不必自己判断"刚才那张牌有没有触发落幕"（那件事事后无法可靠重算：
/// 能量可能在牌的结算过程中被改过，比如新章会回能量）。
///
/// 它本身不带落幕关键词，所以不会自己触发自己。
/// </summary>
public sealed class Requiem : BardCard
{
    private const string HitsKey = "Hits";

    public Requiem()
        : base(0, CardType.Attack, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(3m, ValueProp.Move),
        new DynamicVar(HitsKey, 1m)
    ];

    /// <summary>
    /// 描述里提到落幕，但这张牌**并不拥有**落幕关键词（它不触发落幕，只是监听别人触发）。
    /// 所以只挂 hover，不写进 CanonicalKeywords——否则能量正好花光时能量图标会错误地亮紫色提示环。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Finale)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount((int)DynamicVars[HitsKey].BaseValue)
            .TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>任意卡触发落幕时，从当前所在堆（弃牌/抽牌/消耗）回到手牌。</summary>
    public override async Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword)
    {
        if (keyword != BardKeywords.Finale) return;

        //已在手牌就不动——牌已在手牌时再 Add 会抛 InvalidOperationException
        //（本体 Bolas / MakeItSo / RightHandHand 三张牌都是这个守卫）。
        //手牌满 10 张时引擎会自动改投弃牌堆，属正常行为。
        if (Pile is null || Pile.Type == PileType.Hand) return;

        await CardPileCmd.Add(this, PileType.Hand);
    }

    /// <summary>升级：段数 1 → 2（设计稿里的 `4点伤害（2次）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[HitsKey].UpgradeValueBy(1m);
    }
}
