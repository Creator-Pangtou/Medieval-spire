using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 摄念夺识（Mind Theft）——罕见技能：2（1）费，**消耗**（设计稿 2026-11-25 补上消耗）。
/// **一回合内获得 2 点智慧。所有敌人在本回合失去 2 点力量。**
///
/// 智慧走 <see cref="TemporaryWisdomPower"/>（下回合开始时撤退）；
/// 力量走 <see cref="TemporaryStrengthLossPower"/>（敌人行动回合结束时归还）——
/// 两者都撑过敌方回合，真正削弱这一轮输出。
/// </summary>
public sealed class MindTheft : ScholarCard
{
    private const int WisdomAmount = 2;
    private const int StrengthLoss = 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom),
            HoverTipFactory.FromPower<StrengthPower>()
        ]);

    public MindTheft()
        : base(2, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        await PowerCmd.Apply<TemporaryWisdomPower>(
            choiceContext, owner.Creature, WisdomAmount, owner.Creature, this);

        foreach (Creature enemy in state.HittableEnemies)
        {
            if (!enemy.IsAlive) continue;

            await PowerCmd.Apply<TemporaryStrengthLossPower>(
                choiceContext, enemy, StrengthLoss, owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);
}
