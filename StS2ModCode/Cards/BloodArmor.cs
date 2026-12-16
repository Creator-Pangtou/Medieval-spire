using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.StS2ModCode.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 血铠（Blood Armor）——1 费能力，罕见卡。**带虚无词条**；升级后去掉虚无（2026-12-02 作者口径，
/// 不再降费）。
/// **可叠加**：每层让你在回复生命值时获得等量格挡——2 层就是回多少血给多少格挡再翻一倍
/// （层数即倍率，状态栏显示的就是它）。
///
/// 层数存在 <see cref="BloodArmorPower"/> 的 Amount 上（<c>PowerStackType.Counter</c>），
/// 所以这里**直接叠层**即可——不要像旧版那样"先移除旧实例再施加"，
/// 那样会把已叠的层数整个清掉、变成永远只有 1 层。
///
/// 多人模式：PowerCmd.Apply 标准路径，两边客户端确定性一致。
/// </summary>
public sealed class BloodArmor : StS2Card
{
    /// <summary>每次打出叠 1 层（每层 = 回血时获得等量格挡，由 power 的 Amount 承载）。</summary>
    private const decimal PerStack = 1m;

    /// <summary>虚无词条：升级后被移除（2026-12-02 作者口径）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    /// <summary>卡面提到「格挡」的 hover 说明。
    /// 本牌是**能力牌**：格挡由它挂上的 power 触发，不是打出这张牌就获得，
    /// 所以 <c>GainsBlock</c> 理应为 false、不会自动补这条——只能像这样显式挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public BloodArmor()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //叠层：Counter 型 power，重复打出即 Amount +1（每层各算一次回血格挡）。
        await PowerCmd.Apply<BloodArmorPower>(choiceContext, Owner.Creature, PerStack, Owner.Creature, this);
    }

    /// <summary>升级：去掉虚无（2026-12-02 作者口径，不再降费）。</summary>
    protected override void OnUpgrade()
    {
        RemoveKeyword(CardKeyword.Ethereal);
    }
}
