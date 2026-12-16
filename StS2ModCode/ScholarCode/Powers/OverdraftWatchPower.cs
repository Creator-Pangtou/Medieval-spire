using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 「抄录」的透支结算器（隐藏 power，不出现在 buff 栏）。
///
/// 抄录可以把**法术**词条挂到本体卡上；那些卡没有 <see cref="ScholarCard"/> 的
/// `AfterCardPlayed` 代码路径，所以由这个隐藏 power 接管：每打出一张**非 ScholarCard 的法术牌**
/// （第一段），把 `HasEnoughResourcesFor` 时记下的「费用 − 出牌前能量」换成枯竭。
/// 重放段不记；**自动打出一律跳过**——`CardCmd.AutoPlay`
/// 的 EnergySpent 恒为 0，而卡上的快照可能是更早手牌 UI 的 `CanPlay` 检查留下的旧值
/// （「全知形态」从抽牌堆自动打出的牌会中招，2026-11-30 作者报）。
/// （法力机制 2026-11-29 已删除。）
///
/// 只在抄录真的改了一张非学者牌时才会施加；平时不会存在于玩家身上。
/// </summary>
public sealed class OverdraftWatchPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>纯逻辑用，不显示图标/层数。</summary>
    protected override bool IsVisibleInternal => false;

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Player is not { } player) return;
        if (cardPlay.Card.Owner != player) return;
        if (cardPlay.Card is ScholarCard) return;
        if (!SpellRules.IsSpell(cardPlay.Card)) return;
        if (!cardPlay.IsFirstInSeries) return;

        // 自动打出不付资源（EnergySpent = 0）；卡上的快照可能是更早手牌 UI 的 CanPlay 留下的
        // 旧值（「全知形态」从抽牌堆自动打出的牌会中招，2026-11-30 作者报），一律跳过结算。
        if (cardPlay.IsAutoPlay)
        {
            SpellRules.ConsumeOverdraft(cardPlay.Card);
            return;
        }

        SpellRules.OverdraftSnapshot snapshot = SpellRules.ConsumeOverdraft(cardPlay.Card);
        if (snapshot.Overdraft <= 0) return;

        //诊断日志：与 ScholarCard 同口径，排查"完整能量打出却涨枯竭"这类快照被覆盖的问题。
        MainFile.Logger.Info(
            $"[overdraft] {cardPlay.Card.Id.Entry} (non-scholar): energyBefore={snapshot.EnergyBefore} " +
            $"energyNow={Owner.Player?.PlayerCombatState?.Energy} deficit={snapshot.Overdraft}");

        await PowerCmd.Apply<DepletionPower>(
            choiceContext, Owner, snapshot.Overdraft, Owner, cardPlay.Card);
    }
}
