using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 重奏（Reprise）——1（0）费技能（罕见）。消耗。
/// 获得 5 点格挡。从手牌中选择一张牌，使其获得**回声**。
///
/// 格挡是**无条件**的，写在选牌之前——因为下面那道「没有可贴的牌就提前返回」的守卫
/// 会把整个 OnPlay 截断，格挡若写在守卫后面就会跟着一起丢掉。
///
/// 注意它声明了 <see cref="GainsBlock"/>，所以会**武装韵律**（韵律认的是这个属性，
/// 不是卡牌类型或"技能"标签）。
///
/// 贴上的回声是**常驻**的（<c>AddKeyword</c> 写进这张牌的本地关键词集合，
/// 整场战斗有效），所以那张牌之后每次打出都会回手——包括被乐曲自动打出的那一次。
///
/// 费用保底自动生效：目标牌一旦有了回声，
/// <see cref="BardCard.TryModifyEnergyCostInCombatLate"/> 就会把它压到 ≥1 费，
/// 不需要在这里额外处理。
///
/// X 费牌**允许**被贴回声（设计上确认过）：它的费用由 CostsX 分流，保底对它无效，
/// 所以能量耗尽后能以 X=0 反复打出——这是作者明确接受的。
/// </summary>
public sealed class Reprise : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    /// <summary>见类注释：声明了它，韵律就会盯上这张牌。</summary>
    public override bool GainsBlock => true;

    /// <summary>格挡固定 5 点，不随升级变化（升级只改费用）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(5m, ValueProp.Move)
    ];

    /// <summary>
    /// 描述里提到「回声」，但这张牌**自己不拥有**它——回声是贴给别人的。
    /// 所以只挂 hover。（若写进 CanonicalKeywords，重奏自己也会回手，那是另一张牌了。）
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Echo)
    ];

    public Reprise()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>
    /// 能贴回声的牌。排除**已经有回声**的——再贴一次是空操作（关键词本身是集合），
    /// 等于白扔一张牌。排除之后"手上全是有回声的牌"也会让池子变空，
    /// 由下面那道前置检查兜住。
    /// </summary>
    private static bool CanEcho(CardModel card)
        => !MelodyHelper.HasLocalKeyword(card, BardKeywords.Echo);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        //格挡在最前面，无条件给——后面的守卫会提前 return，写它后面就一起丢了。
        await CreatureCmd.GainBlock(owner.Creature, DynamicVars.Block, cardPlay);

        //⚠️ 必须先确认**确实存在**可贴的牌，再开选牌界面。
        // CardSelectorPrefs 的 Cancelable 默认 false，且 (prompt, 1) 意味着 MinSelect=MaxSelect=1，
        // 所以「打开界面但一个可选项都没有」会把玩家卡死在一个无法退出的选牌屏里。
        // （空手牌、或手上每张都已经有回声，都会走到这里。）
        if (!PileType.Hand.GetPile(owner).Cards.Any(CanEcho)) return;

        CardModel? picked = (await CardSelectCmd.FromHand(choiceContext, owner,
            new CardSelectorPrefs(SelectionScreenPrompt, 1), CanEcho, this)).FirstOrDefault();

        if (picked is null) return;

        //回声的费用保底是"算出来的值"（BardCard.TryModifyEnergyCostInCombatLate），
        //不是发事件的修饰符——而 AddKeyword 触发的 KeywordsChanged 只会让手牌闪一下
        //（NHandCardHolder 订阅了它，但那个 Flash 不碰费用数字）。
        //所以如果这张牌原本低于 1 费，手牌上的数字必须手动刷一次，
        //否则会出现"显示 0 费、实际扣 1 费"的错位。
        bool floorKicksIn = picked.EnergyCost.GetAmountToSpend() < 1;

        picked.AddKeyword(BardKeywords.Echo);

        if (floorKicksIn)
        {
            NCard.FindOnTable(picked)?.PlayRandomizeCostAnim();
        }
    }

    /// <summary>升级：费用 1 → 0。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
