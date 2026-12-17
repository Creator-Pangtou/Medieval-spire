using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 进步（Progress）——罕见**能力**：1 费，**虚无**（作者 2026-11-25 加）。
/// **每当你在战斗中升级一张卡牌，获得 3（4）点格挡。**
///
/// 升级检测靠 `Patches/CardUpgradeNotifyPatch` 全局广播。
/// 虚无是本体关键词：回合结束还留在手里没打出就自动消耗（引擎 DoTurnEnd 处理，不需要代码）。
/// </summary>
public sealed class Progress : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ProgressPower>("Block", 3m)
    ];

    public Progress()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ProgressPower>(
            choiceContext, owner.Creature, DynamicVars["Block"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Block"].UpgradeValueBy(1m);
}
