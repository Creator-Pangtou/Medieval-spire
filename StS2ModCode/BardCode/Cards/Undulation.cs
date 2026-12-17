using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.BardCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 跌宕起伏（Undulation）——1 费能力（罕见）。虚无，升级后移除虚无。
/// 每当剩余能量变化时，获得 1 点格挡。
///
/// 「变化」按**事件次数**计：一张 1 费、回 2 能量的牌会触发两次
/// （扣费一次 + 回能一次），这也是设计稿括注里给的验收点。
/// 效果写在 <see cref="UndulationPower"/> 里——它是本工程唯一订阅游戏事件的地方，
/// 原因与代价见那个类的注释。
/// </summary>
public sealed class Undulation : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    /// <summary>卡面提到「格挡」的 hover 说明。
    /// 本牌是**能力牌**：格挡由它挂上的 power 触发，不是打出这张牌就获得，
    /// 所以 <c>GainsBlock</c> 理应为 false、不会自动补这条——只能像这样显式挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public Undulation()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        await PowerCmd.Apply<UndulationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}
