using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 荒疫来袭（Blightfall）—— 1 费罕见技能，**多人模式专属**。
/// **本回合内**，每当**其他玩家**造成攻击伤害，给予那个敌人 4（升级 6）层[疫病]。
///
/// 触发与窗口的全部细节（判据照本体 `EnvenomPower`、"本回合"要挂玩家侧回合末、
/// 以及"队友自伤不该喂疫病"那道闸）都在 <see cref="BlightfallPower"/> 里，这里只负责挂上它。
///
/// ⓘ 与「承担」是一对：承担替队友**接**减益，本卡借队友的**手**撒疫病 ——
///   瘟疫医生在多人里的定位就是"队友出手，我来算账"。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/blightfall.png` + `big/`；
///    状态图标 `images/powers/blightfall_power.png`。
/// </summary>
public sealed class Blightfall : StS2Card
{
    private const string _powerKey = "BlightfallPower";

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BlightfallPower>(4m)
    ];

    /// <summary>描述里提到「疫病」→ 挂 power hover（power 不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public Blightfall()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //挂在**自己**身上（判据里的"其他玩家"= 除了自己以外的玩家，见 power 的注释）。
        await PowerCmd.Apply<BlightfallPower>(choiceContext, Owner.Creature,
            DynamicVars[_powerKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：每次触发的疫病 4 → 6（费用不变）。
        DynamicVars[_powerKey].UpgradeValueBy(2m);
    }
}
