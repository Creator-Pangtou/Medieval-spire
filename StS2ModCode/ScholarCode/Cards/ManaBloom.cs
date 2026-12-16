using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔力花（Mana Bloom）——罕见能力：1（0）费。
/// **每回合第一次获得枯竭时，少获得 1 层。**（可叠加：N 层 = 第一次少 N 层）
/// （2026-11-29 作者的重新设计：旧的「法力」相关内容作废，改为枯竭减免。）
///
/// 逻辑在 <see cref="ManaBloomPower"/>（`TryModifyPowerAmountReceived` 入体前拦截）。
/// 卡面只说 1 层，power 的 smartDescription 按层数显示实际减免。
/// </summary>
public sealed class ManaBloom : ScholarCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Depletion)
        ]);

    public ManaBloom()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ManaBloomPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
