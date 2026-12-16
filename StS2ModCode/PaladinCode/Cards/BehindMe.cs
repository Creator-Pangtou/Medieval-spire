using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 护至身后（Behind Me）——多人专属罕见技能：**0 费**。
/// 选择另一位玩家：**本回合所有要对那名玩家发起的攻击都转移到你身上**。
///
/// ## 机制直接套用本体无色多人卡「拦截」（Intercept）
/// 2026-11-14 作者口径：描述与做法照抄拦截，**但不获得格挡**。
/// 拦截的写法就是给目标贴本体 <see cref="CoveredPower"/>（它会自动在保护者身上挂
/// `InterceptPower`、把被保护者的攻击伤害清零并让保护者承担）；这里一字不差地复用，
/// 不再走本模组自己那套 `CoveredByPaladinPower` 的重定向。
///
/// 与拦截的差异只有两点（都是作者定的）：
///  · **0 费**（拦截 1 费）；
///  · 升级给「保留」（拦截升级加格挡）。
/// </summary>
public sealed class BehindMe : PaladinCard
{
    /// <summary>多人专属：单人局不进奖励池。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint =>
        CardMultiplayerConstraint.MultiplayerOnly;

    public BehindMe()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //与本体「拦截」完全相同的做法；它会在保护者身上自动挂 InterceptPower。
        await PowerCmd.Apply<CoveredPower>(
            choiceContext, target, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
