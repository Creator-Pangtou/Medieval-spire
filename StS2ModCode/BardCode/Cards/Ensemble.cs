using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 合唱（Ensemble）—— 1 费罕见技能，**多人模式专属**。
/// [升调]：**所有玩家**获得 6（升级 8）层[活力]。[降调]：**所有玩家**获得 6（8）层[韵律]。
///
/// ## 与「变奏曲」同一套写法（原属迸发，2026-10-30 效果对调）
/// 用基类的 <c>TriggerUpbeat</c> / <c>TriggerDownbeat</c> 包住两段效果 ——
/// **按当时成立的那个关键词二选一**（两个关键词数学上互斥）；
/// 费用与上一张相同时两个都不成立，这张牌就白打了（设计上如此，与「变奏曲」同样的风险）。
/// 走 Trigger* 包装还带来合奏形态的联动：每次触发各施加一层。
///
/// ⓘ 发的是**每个玩家**（含自己）——照本体「一心化万」OneForAll 的 `CombatState.Players` 循环。
///   死者收不到（`PowerCmd.Apply` 自己会因 `CanReceivePowers` 静默跳过，不会报错）。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/ensemble.png` + `big/`。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.113/0.114 本体新增 Models.Cards.Ensemble）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-ENSEMBLE
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-ENSEMBLE")]
public sealed class BardEnsemble : BardCard
{
    private const string _vigorKey = "VigorPower";
    private const string _cadenceKey = "CadencePower";

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    /// <summary>升调 / 降调两个关键词都挂（同「变奏曲」）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(6m),
        new PowerVar<CadencePower>(6m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    public BardEnsemble()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Player player in combatState.Players)
            {
                await PowerCmd.Apply<VigorPower>(choiceContext, player.Creature,
                    DynamicVars[_vigorKey].BaseValue, owner.Creature, this);
            }
        });

        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Player player in combatState.Players)
            {
                await PowerCmd.Apply<CadencePower>(choiceContext, player.Creature,
                    DynamicVars[_cadenceKey].BaseValue, owner.Creature, this);
            }
        });
    }

    /// <summary>滑弦强制触发：升调 = 所有玩家活力；降调 = 所有玩家韵律。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (CombatState is not { } combatState) return;
        if (Owner is not { } owner) return;

        if (keyword == BardKeywords.Upbeat)
        {
            foreach (Player player in combatState.Players)
            {
                await PowerCmd.Apply<VigorPower>(choiceContext, player.Creature,
                    DynamicVars[_vigorKey].BaseValue, owner.Creature, this);
            }
        }
        else if (keyword == BardKeywords.Downbeat)
        {
            foreach (Player player in combatState.Players)
            {
                await PowerCmd.Apply<CadencePower>(choiceContext, player.Creature,
                    DynamicVars[_cadenceKey].BaseValue, owner.Creature, this);
            }
        }
    }

    protected override void OnUpgrade()
    {
        //升级：活力 / 韵律 6 → 8，费用不变。
        DynamicVars[_vigorKey].UpgradeValueBy(2m);
        DynamicVars[_cadenceKey].UpgradeValueBy(2m);
    }
}
