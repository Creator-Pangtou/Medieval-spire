using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Aura;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 光环增幅（Aura Amplification）——罕见能力：1（0）费。
/// 你的光环额外持续一回合（可叠加）。
///
/// 打出时：
///   1. 施加/叠加 <see cref="AuraAmplificationPower"/>；
///   2. 光环堆里**已有**的光环剩余回合立刻 +1（native 与通用光环都处理）。
/// 之后打出的光环，回合开始的触发次数 = 2 + power 层数（见
/// <see cref="PaladinAuraCard.OnPlay"/> 与 <see cref="AuraManagerPower"/>）。
/// 升级只降自身费用（1→0）。
/// </summary>
public sealed class AuraAmplification : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Aura)
    ];

    public AuraAmplification()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<AuraAmplificationPower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);

        // 打出时：光环堆里已有的光环立即 +1 回合（新旧两类光环都处理）。
        CardPile pile = AuraPile.Aura.GetPile(owner);
        foreach (CardModel card in pile.Cards)
        {
            if (card is PaladinAuraCard aura)
            {
                aura.RemainingTurns += 1;
            }
            else if (GenericAura.StateFor(card) is { } state)
            {
                state.RemainingTurns += 1;
            }
        }

        // 剩余回合数变了但牌堆内容没变，主动通知详情页重建卡面描述。
        pile.InvokeContentsChanged();
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
