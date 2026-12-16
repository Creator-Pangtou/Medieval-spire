using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 多重抵御（Layered Defenses）—— 1（0）费稀有**能力**，**多人模式专属**。
/// **所有玩家**（自己与队友，不分卡是谁的）"可以获得[格挡]的卡牌"获得熟练：
/// **这张牌获得的格挡 +1**。（设计稿参考故障机器人的「一心化万」）
///
/// 效果完全由 <see cref="LayeredDefensesPower"/> 承载（格挡加算钩子），
/// 卡面那行「熟练：…」由 <see cref="Patches.LayeredDefensesTextPatch"/> 现算追加 ——
/// 两者都以"场上有人打出过本卡"为准，所以**后来才抽到的防御牌同样吃得到**。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/layered_defenses.png` + `big/`；
///    状态图标 `images/powers/layered_defenses_power.png`。
/// </summary>
public sealed class LayeredDefenses : StS2Card
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    /// <summary>描述里提到「格挡」→ 挂本体那条通用格挡 hover；提到「熟练」→ 挂自定义关键词那条（照「内啡肽」）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block),
        HoverTipFactory.FromKeyword(PlagueDoctorKeywords.Mastery)
    ];

    public LayeredDefenses()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //给**每个玩家**各挂一份（照本体「一心化万」OneForAll 的 OnPlay 循环）——
        //"所有人的牌都吃"是靠"人手一份 + 钩子只认自己主人的牌"实现的，
        //别改成"只挂自己 + 钩子不看主人"：那样队友格挡时会被场上多份 power 重复累加。
        foreach (Player player in CombatState?.Players ?? [])
        {
            await CreatureCmd.TriggerAnim(player.Creature, "PowerUp", player.Character.PowerUpAnimDelay);
            await PowerCmd.Apply<LayeredDefensesPower>(choiceContext, player.Creature, 1m, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1 → 0（加成的数值固定 +1，设计稿的括号只加在费用上）。
        EnergyCost.UpgradeBy(-1);
    }
}
