using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 延缓（Stall）——0 费技能，普通卡。
/// 所有敌人在本回合失去 5（7）点力量（回合结束恢复，复刻原版 PiercingWail）；
/// 自身在下回合开始时获得 1 层易伤（DelayedVulnerablePower）。
/// </summary>
public sealed class Stall : StS2Card
{
    private const string _strengthLossKey = "StrengthLoss";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_strengthLossKey, 5m)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<VulnerablePower>()
    ];

    public Stall()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;
        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //所有敌人本回合失去力量（回合末自动恢复）。
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<StallStrengthDown>(choiceContext, enemy, DynamicVars[_strengthLossKey].BaseValue, Owner.Creature, this);
        }

        //自身下回合开始时获得易伤（可被净化）。
        await PowerCmd.Apply<DelayedVulnerablePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：失去力量 5→7。
        DynamicVars[_strengthLossKey].UpgradeValueBy(2m);
    }

}