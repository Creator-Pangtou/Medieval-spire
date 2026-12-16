using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 创作（Composition）——1 费技能（稀有）。消耗。
/// 你打出的下 1（2）张牌获得**乐曲**。
///
/// 充能由 <see cref="CompositionPower"/> 承载（所以能跨回合保留到用光为止）。
/// 它给牌贴乐曲的时机、以及"要不要跳过创作自己那一次"的坑，都写在那个 power 的注释里。
///
/// 两个有意的行为（都已与作者确认）：
///  · **乐曲牌的自动打出也消耗充能**——凡"打出"皆算，不分主动还是自动；
///  · 给**已经有乐曲**的牌贴是空操作，但**照样消耗充能**（它就是"你打出的下一张牌"）。
///
/// 它**自己不拥有**乐曲（是贴给别人的），所以描述里的「乐曲」只挂 hover。
/// </summary>
public sealed class Composition : BardCard
{
    /// <summary>充能层数（基础 1，升级 2）——设计稿里的 `下1（2）张`。</summary>
    private const string ChargesKey = "Charges";

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ChargesKey, 1m)
    ];

    public Composition()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<CompositionPower>(choiceContext, Owner.Creature,
            DynamicVars[ChargesKey].BaseValue, Owner.Creature, this);

        //⚠️ 贴上之后紧接着的那一次 AfterCardPlayed **就是这张牌自己的**。
        // 不跳过的话，power 会当场把刚上的充能吃光、还把乐曲贴给「创作」本身。
        Owner.Creature.GetPower<CompositionPower>()?.ArmSkipOwnPlay();
    }

    /// <summary>升级：充能 1 → 2（设计稿里的 `下1（2）张`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[ChargesKey].UpgradeValueBy(1m);
    }
}
