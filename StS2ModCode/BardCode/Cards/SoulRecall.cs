using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Patches;
using StS2Mod.BardCode.Powers;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 挽魂（Soul Recall）—— 1 费罕见技能，**多人模式专属**。消耗。**升级后获得"保留"**。
/// 以 **1 点生命值**复活一名倒下的队友，并使其获得一个**额外回合**。
/// （2026-10-14 由「再起 / Encore」改名而来。）
///
/// ## 目标选择：**只能点倒下队友**（靠 <see cref="SoulRecallTargetPatch"/> 改写判据）
/// （目标类型用 `AnyAlly` ＝ 除自己以外的任意玩家；原因见构造函数上方的注释。）
///
/// 引擎默认的 `CardModel.IsValidTarget` 对**任何**目标都要求 `IsAlive`，
/// 所以"选中死者"这一步是补丁做的：**只对挽魂这一张卡**、
/// 把合法目标改写成"**玩家 && 已死亡**"——于是拖牌时活着的队友反而不亮、倒下的队友才亮，
/// 点（或拖到）他那具倒在场上的立绘即选中（与平时选敌人/队友是同一套拖放流程）。
/// 单人局没有"倒下的队友"，这张牌自然无合法目标 → 打不出去。
///
/// ## "复活"= 对尸体用 `CreatureCmd.Heal`
/// 死亡玩家的生物**仍留在战斗里**（只是 `IsDead`），所以复活就是把它治回 1 点血 ——
/// 照本体「重新接合」`ReattachPower` 的做法。`CreatureCmd.Heal` 内部本来就有 `if (isDead)` 分支
/// 专门处理"治疗即复活"的画面与状态（顺带：它对玩家**在战斗收尾阶段也照治不误**）。
///
/// ## 额外回合：与「时之沙」药水同一个 power
/// 挂 <see cref="BardExtraTurnPower"/>。引擎在**玩家侧回合结束、切到敌方之前**
/// （`SwitchFromPlayerToEnemySide`）遍历**所有玩家**问 `ShouldTakeExtraTurn` ——
/// 所以被复活的队友**当轮就能立刻打一个完整回合**，而且不占用他下一轮的回合。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/soul_recall.png` + `big/`。
/// </summary>
public sealed class SoulRecall : BardCard
{
    /// <summary>多人模式专属卡（单人没有"倒下的队友"）。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BardExtraTurnPower>()
    ];

    //⚠️ **必须用 `AnyAlly`，不能用 `AnyPlayer`**：鼠标/手柄的**单体选目标**只在
    //   `AnyEnemy || AnyAlly` 时才启动（`NMouseCardPlay` / `NControllerCardPlay` 的 `TargetSelection` 分派），
    //   `AnyPlayer` 会落到 `MultiCreatureTargeting`（**压根不选目标**）→ `_target` 恒为 null →
    //   `CanPlayTargeting(null)` 里 `IsValidTarget(null)` 拦下、**静默取消**
    //   （2026-10-14 线上实测：拖到尸体上能高亮，但打不出、日志里连 `PlayCardAction` 都没有）。
    //   `AnyAlly` 的语义正好是「除自己以外的任意玩家」；「只能选已死者」由
    //   <see cref="Patches.SoulRecallTargetPatch"/> 那道 `IsValidTarget` 补丁把关。
    //   代价：`AnyAlly` 自带「场上没有其他存活玩家就不能打」的闸（`NoLivingAllies`）——
    //   那恰恰是本卡的正常场景，已由 <see cref="Patches.SoulRecallCanPlayPatch"/> 放行。
    public SoulRecall()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyAlly)
    {
    }

    /// <summary>有队友倒下才打得出去（没有合法目标时引擎本来也会拦，这条只是把理由说清楚）。</summary>
    protected override bool IsPlayable => DownedTeammates().Count > 0;

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        //目标 = 玩家在拖放里点中的那名**已死亡队友**（合法性由 SoulRecallTargetPatch 把关）。
        if (cardPlay.Target is not { IsPlayer: true, IsDead: true } target) return;
        if (target.Player is not { } revived) return;

        await CreatureCmd.TriggerAnim(owner.Creature, "Cast", owner.Character.CastAnimDelay);

        //① 以 1 点生命值复活（对尸体治疗 = 复活，照本体 ReattachPower）。
        //   ⚠️ 这 1 点血**不计入任何「回血」账本**（作者 2026-10-14 拍板）：
        //   在抑制窗口内调用 ⇒ `Hook.AfterCurrentHpChanged` 的广播被整条跳过，
        //   血针 / 感染针 / 血铠 / 瘟疫形态 / 注射器 / 木马 那类累计都看不到这一次。
        //   见 <see cref="SoulRecallHealSuppression"/>（复活不是治疗）。
        using (SoulRecallHealSuppression.Suppress())
        {
            await CreatureCmd.Heal(revived.Creature, 1m);
        }

        //② ⚠️ **把牌组重新铺回抽牌堆** —— 否则这个「额外回合」根本没牌可抽（2026-10-14 实测）。
        //   引擎在玩家死亡时会走 `CombatManager.RemoveDeadPlayerCardsFromCombat`：把死者的
        //   **手牌 / 抽牌堆 / 弃牌堆 / 消耗堆 / 出牌堆**五堆**全部移出战斗**（`CardPileCmd.RemoveFromCombat`），
        //   而本体的 `Player.ReviveBeforeCombatEnd()` 复活的**只是血**（`CreatureCmd.Heal(Creature, 1)`）——
        //   它只在战斗**结束前**用得上（那时牌堆本来就要拆掉），战斗中复活必须自己把牌补回来。
        //   补法用引擎自己的 `PopulateCombatState`：把**牌组**逐张克隆进抽牌堆，再按其私有 RNG
        //   洗一遍（与开战时同一条 `RunState.Rng.Shuffle` ⇒ 两端一致，多人安全）。
        //   守卫：只在**五堆全空**（= 确实被死亡处理剥光过）时才铺，
        //   免得复活一个"牌还在"的玩家时凭空多出一副牌。
        if (revived.PlayerCombatState is { } pcs
            && pcs.Hand.Cards.Count == 0
            && pcs.DrawPile.Cards.Count == 0
            && pcs.DiscardPile.Cards.Count == 0
            && pcs.ExhaustPile.Cards.Count == 0
            && pcs.PlayPile.Cards.Count == 0
            && revived.Creature.CombatState is CombatState state)   // ICombatState → 具体类型（运行时就是它）
        {
            EngineCompat.PopulateCombatState(revived, revived.RunState.Rng.Shuffle, state);
        }

        //② 给他一个额外回合（与时之沙药水同一个 power）。
        await PowerCmd.Apply<BardExtraTurnPower>(choiceContext, revived.Creature, 1m, owner.Creature, this);
    }

    /// <summary>所有**已经倒下**的玩家（按玩家顺序，含自己）。</summary>
    private List<Player> DownedTeammates()
        => CombatState is { } combatState
            ? combatState.Players.Where(player => player.Creature.IsDead).ToList()
            : [];

    protected override void OnUpgrade()
    {
        //升级：获得"保留"（设计稿的 `消耗。（保留。）`；费用与效果都不变）。
        AddKeyword(CardKeyword.Retain);
    }
}
