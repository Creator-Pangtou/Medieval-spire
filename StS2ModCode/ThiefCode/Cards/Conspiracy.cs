using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 同谋（Conspiracy）—— 0 费罕见技能，**多人模式专属**。
/// 另一名玩家在本回合获得 5（7）点[技巧]（设计稿：「参考猎手的卡牌消影」）。
///
/// ## 为什么是"临时技巧"而不是直接给技巧
/// 技巧是**常驻** power（<see cref="FinessePower"/>，加算到非黑色牌的伤害与格挡）。
/// 设计稿写的是"**本回合**获得"，所以走的必须是临时那一套 —— 直接复用
/// <see cref="ConspiracyFinessePower"/>（临时属性 power 家族，与「技巧打击」同源）：
/// 它自己把这笔点数加到真属性上，回合结束时连本带利撤掉，玩家在 buff 栏能看见"这份是要还的"。
///
/// ⓘ 对非盗贼角色来说技巧尤其有效：它的判据是"**非黑色牌**"（非盗贼卡池的牌），
///   所以队友的整套卡都吃这 N 点加算 —— 伤害与格挡两侧都吃（见 <see cref="FinessePower"/> 的注释）。
///
/// ## 与「共犯」的分工
/// 共犯给的是**预谋**（只强化盗贼自己的攻击、乘法）；本卡给的是**技巧**（强化别人的牌、加算）。
/// 两张都是"把资源借给队友"，但作用面刻意错开。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/conspiracy.png` + `big/`；
///    状态图标复用 `images/powers/temporary_finesse_power.png`。
/// </summary>
public sealed class Conspiracy : ThiefCard
{
    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ConspiracyFinessePower>(5m)
    ];

    /// <summary>描述里提到「技巧」→ 挂真属性的 hover（临时 power 的 hover 由它自己那条补）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FinessePower>()
    ];

    public Conspiracy()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (target.Player is null) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        await PowerCmd.Apply<ConspiracyFinessePower>(choiceContext, target,
            DynamicVars["ConspiracyFinessePower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：5 → 7（费用不变，本来就是 0 费）。
        DynamicVars["ConspiracyFinessePower"].UpgradeValueBy(2m);
    }
}
