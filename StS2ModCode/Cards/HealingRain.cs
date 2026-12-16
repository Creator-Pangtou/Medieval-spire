using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Patches;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 疗愈之雨（Healing Rain）——1 费技能，罕见卡。**多人模式专属**（2026-10-14 作者指定）。
/// 所有角色（含敌人）获得 4（5）层再生。消耗。
/// </summary>
public sealed class HealingRain : StS2Card
{
    /// <summary>
    /// **多人模式专属**：单人跑团的卡池/奖励/商店里都不会出现它（手里的旧牌照常能打）。
    /// 引擎按跑团的 `RunState.CardMultiplayerConstraint` 在 `CardPoolModel.GetUnlockedCards` 里
    /// 剔除"对面阵营"的卡 —— 本模组自己的随机造牌/偷取入口也都带了那个参数，
    /// 本体的多人专属卡（Coordinate / Flanking / GangUp…）用的是同一套开关。
    /// </summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<RegenPower>(4m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public HealingRain()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MedievalSpire.CardEffects.CyanPlague.Entry.Rain(this);
        if (Owner.Creature.CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //所有角色 = 战斗中全部存活生物（玩家方+敌方）。
        //⚠️ 多人模式下引擎会把"施加到敌人身上"的 power 层数自动放大（× 玩家数 × 幕系数）——
        //   再生（RegenPower）正好开着这个开关，敌人会拿到比卡面多的层数（2026-10-14 作者拍板：按卡面值）。
        //   挂起只影响这一次施加（含敌我双方，玩家侧本来就不乘），见 PowerMultiplayerScaling 的注释。
        using (PowerMultiplayerScaling.Suppress<RegenPower>())
        {
            foreach (Creature creature in combatState.Creatures.Where(c => c.IsAlive).ToList())
            {
                await PowerCmd.Apply<RegenPower>(choiceContext, creature, DynamicVars["RegenPower"].BaseValue, Owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        //升级：再生 4→5。
        DynamicVars["RegenPower"].UpgradeValueBy(1m);
    }
}
