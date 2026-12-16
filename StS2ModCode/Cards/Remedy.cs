using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 伤药（Remedy）——0 费技能 Token 卡（类似燃料/匕首，只能被“调制”生成）。
/// 使用后获得 3（4）层再生。消耗。
/// 隐藏机制：showInCardLibrary=false（原版正规参数，图鉴网格直接过滤），
/// 挂职业池（继承 StS2Card 的 [Pool]）保证 Pool 解析/能量图标/hover 预览正常；
/// Token 稀有度不进任何卡牌奖励。
/// 注：曾改挂独立不注册的 RemedyTokenPool——导致 Pool getter 抛
/// "not in any card pool"（连带 Mock 池 "You monster!" 异常），hover broken card、能量图标空白，已废弃。
/// </summary>
public sealed class Remedy : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RegenPower>(3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    //战斗内的"随机生成一张牌"效果（技能药水/奥林酸药水/发现/白噪音…）都走 CardFactory.FilterForCombat：
    //它只要求 CanBeGeneratedInCombat，外加排除 Basic/Ancient/Event——**Token 不在排除之列**。
    //原版 Token 卡（燃料/灵魂/匕首）靠"不在职业卡池里"天然避开，而伤药为了 Pool 解析/hover/能量图标
    //必须挂在职业池上（见类注释），所以只能显式关掉这个开关，否则技能药水能开出伤药。
    //注：不影响"调制/消毒"——它们走 CardCmd.TransformTo / CombatState.CreateCard，不经过该过滤。
    public override bool CanBeGeneratedInCombat => false;

    public Remedy()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<RegenPower>(choiceContext, Owner.Creature, DynamicVars["RegenPower"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        DynamicVars["RegenPower"].UpgradeValueBy(1m);
    }
}
