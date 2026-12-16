using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 精心谋划（Meticulous Planning）—— 罕见技能：0 费，
/// **本回合内，预谋值不会发生变化**（加不上、也清不掉）。**消耗**。**升级后获得「保留」**。
///
/// ## 它是"爆发回合"的开关
/// 预谋的节奏是"攒 → 一发 → 清空"，所以平常一回合只能用一次满倍率的攻击。
/// 锁住预谋一回合，这一回合里**每一下攻击都带着满额倍率**（多段攻击、多张攻击牌全部吃满）；
/// 代价是这一回合**也产不出预谋**（谋划/藏匿/寻找线索那些加值全被吃掉）。
/// 升级给的「保留」是为了让你**挑**那一回合再打，而不是抽到就烧掉（设计稿的 `（保留）`）。
///
/// 规则全在 <see cref="PremeditationLockPower"/>（它同时锁住 `Premeditation.GainAsync` 与
/// 打出攻击牌后的整叠清空，两道闸共用同一个 `IsActive` 判据）。
///
/// ⚠️ 这张牌**不挂**「预谋」关键词 —— 它只是"提到预谋"，不是产预谋的牌
/// （挂了会让非盗贼角色打它时头顶冒出空槽）。hover 走 `ExtraHoverTips` 里的
/// <c>PremeditationTip</c>，与绞杀/暗箭/黑色斗篷那批"提到预谋"的牌同一写法。
/// </summary>
public sealed class MeticulousPlanning : ThiefCard
{
    /// <summary>
    /// **消耗**（设计稿写在括号外 → 常驻）。
    /// ⚠️「保留」**不在这里**：设计稿写的是 `（保留）`，按本工程的括号口径**括号内 = 升级后才获得**
    /// （同「目光长远」的 `（固有）`、「充分准备/暗中观察/一应俱全/殒命暗影」的 `（保留）`），
    /// 所以它走下面的 <see cref="OnUpgrade"/> → `AddKeyword`。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public MeticulousPlanning()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>
    /// 卡面提到「预谋」（关键词 hover）+ 本牌挂上的那个冻结 power（power hover）——
    /// 两条都要手挂：自定义关键词与自定义 power 都不会自动挂。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        PremeditationTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //1 层 = 纯标记（`StackType.Single`），回合结束自灭（见 power 注释）。
        await PowerCmd.Apply<PremeditationLockPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>
    /// 升级：获得**保留**（设计稿的 `（保留）` —— 括号内 = 升级后才有的，见 `CanonicalKeywords` 的注释）。
    /// 卡面不用改文案：内置关键词的标签由引擎自己画，升级后那张会自动多出「保留」。
    /// </summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
