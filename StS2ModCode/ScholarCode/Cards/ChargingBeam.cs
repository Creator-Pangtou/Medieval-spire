using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 充能光束（Charging Beam）——1 费普通攻击（2026-12-03 作者新增）。
/// **对所有敌人**造成 6（16）点伤害。**将这张牌永久降级。**
///
/// 「永久降级」的口径（照本体遗传算法 / 巨镰的 `DeckVersion` 写法）：
///  · 战斗中的这张牌是战斗克隆，先 `CardCmd.Downgrade(this)` 让本场后续（弃牌堆/再抽到）立刻变基础版；
///  · 再对 `DeckVersion`（牌组里的本体）执行 `CardCmd.Downgrade`——跨战斗保留、写入跑图历史；
///  · 放在 `AfterCardPlayed` 里做（而不是 OnPlay 中途改自己的升级状态）；
///  · 钩子会对**所有**出牌广播，必须 `cardPlay.Card == this` 才处理。
///
/// 本体 `CardCmd.Downgrade` 是直接回到 0 级（本卡 MaxUpgradeLevel = 1，等价于降一级）。
/// </summary>
public sealed class ChargingBeam : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    public ChargingBeam()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).TargetingAllOpponents(combatState)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    public override Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card != this)
        {
            return Task.CompletedTask;
        }

        //牌组本体：永久降级（跨战斗保留）。
        if (DeckVersion is { IsUpgraded: true } deckCard)
        {
            CardCmd.Downgrade(deckCard);
        }

        //当前战斗克隆：本场弃牌堆/再抽到也立刻显示基础版。
        if (IsUpgraded)
        {
            CardCmd.Downgrade(this);
        }

        return Task.CompletedTask;
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 6 → 16（一次性大伤害；打出后永久降回基础版）。
        DynamicVars.Damage.UpgradeValueBy(10m);
    }
}
