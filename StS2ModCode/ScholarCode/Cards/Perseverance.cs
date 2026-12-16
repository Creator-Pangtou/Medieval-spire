using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 坚持不懈（Perseverance）——稀有**能力**：1（0）费。
/// **你每打出 4 张已升级的牌，抽 1 张牌。**
///
/// 计数在 <see cref="PerseverancePower"/>：形制照本体「环绕轨道」OrbitPower——
/// **Instanced**（每张坚持不懈各自独立计数，互不干扰）+ `DisplayAmount` 显示倒计数
/// （4 → 3 → 2 → 1 → 抽牌后回到 4）。
/// </summary>
public sealed class Perseverance : ScholarCard
{
    public Perseverance()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<PerseverancePower>(
            choiceContext, owner.Creature, 1m, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
