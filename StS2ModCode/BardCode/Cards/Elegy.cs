using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 安魂曲（Elegy）——2 费技能（稀有）。
/// **乐曲**（抽到时自动打出）、**回声**（打出后回手）。落幕：杀死所有当前生命值小于等于 20（30）的敌人。
/// **每次打出后，斩杀阈值提高 10（本场战斗中累积，进战斗时重置）。**
///
/// 阈值存在 DynamicVar 里（`{Threshold:diff()}`），所以卡面描述显示的是**当前值**——
/// 打完一次就从 20 变 30，玩家看得见成长。成长发生在结算**之后**，
/// 因此本次打出用的仍是打出前的阈值。
///
/// 回声（见 <see cref="BardKeywords.Echo"/>）是后加的：牌回手 → 手打一次就多成长 10，
/// 成长因此比"每回合打一次"的时代快得多；代价是它的费用保底为 1（本牌 2 费，不受影响）。
///
/// 与「休止符」同款：描述里提到落幕，而且这张牌**确实拥有**落幕关键词
/// （不是只挂 hover），所以能量正好花光时能量图标会亮紫环、效果真的触发。
///
/// 斩杀**只播灾厄同款的死亡特效**，然后走正常的 <c>CreatureCmd.Kill</c>（不是造成伤害）——
/// 所以**无视格挡**，判定看的是 `CurrentHp`（生命值，不含格挡）。Kill 默认 force:false，
/// 因此"免疫死亡"类的保命效果仍然生效。
///
/// 特效为什么不直接用公开的 <c>DoomPower.DoomKill</c>：它会额外广播
/// <c>Hook.AfterDiedToDoom</c>，那次击杀会被算成**"死于灾厄"** ——
/// 本体遗物「修书刀」等会因此跟着回血。这里只要表现，所以直接调公开的
/// <c>NDoomVfx.Create(...)</c> 自己播（见 <see cref="PlayDoomDeathVfx"/>）。
/// <c>shouldDie: false</c>：不把尸体卷进特效里（那个分支是给"从灾厄中消失"的怪物用的），
/// 我们之后要走正常的死亡流程。
///
/// 注意它是技能牌但目标类型是 AllEnemies：和本体的末日降临一样，
/// 不需要选目标，效果作用于全体。
/// </summary>
public sealed class Elegy : BardCard
{
    private const string ThresholdKey = "Threshold";

    /// <summary>基础斩杀阈值——设计稿牌面上的 20。</summary>
    private const decimal BaseThreshold = 20m;

    /// <summary>升级加成——设计稿里的 `20（30）`。</summary>
    private const decimal UpgradeBonus = 10m;

    /// <summary>每次打出后阈值提高多少（设计稿：本场战斗中此阈值提高 10）。</summary>
    private const decimal GrowthPerPlay = 10m;

    /// <summary>
    /// 关键词角标顺序即此处的书写顺序：**乐曲 → 回声 → 落幕**（与摇篮曲同款）。
    /// 三个都是自定义关键词，引擎不会替你排，得逐卡指定。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, BardKeywords.Echo, BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ThresholdKey, 20m)
    ];

    public Elegy()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.AllEnemies)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        int threshold = (int)DynamicVars[ThresholdKey].BaseValue;

        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            Creature[] doomed =
            [
                .. combatState.HittableEnemies.Where(enemy => enemy.CurrentHp <= threshold)
            ];

            //逐个体播特效再杀（顺序照抄本体 DoomKill 的写法，只是不广播 AfterDiedToDoom）。
            foreach (Creature enemy in doomed)
            {
                PlayDoomDeathVfx(enemy);
                await CreatureCmd.Kill(enemy);
            }
        });

        //结算完之后才成长——这次打出用的仍是打出前的阈值。
        DynamicVars[ThresholdKey].BaseValue += GrowthPerPlay;
    }

    /// <summary>滑弦强制触发：落幕 = 杀死当前生命值不高于阈值的敌人（不触发本牌的阈值成长）。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;
        if (CombatState is not { } combatState) return;

        int threshold = (int)DynamicVars[ThresholdKey].BaseValue;
        Creature[] doomed =
        [
            .. combatState.HittableEnemies.Where(enemy => enemy.CurrentHp <= threshold)
        ];

        foreach (Creature enemy in doomed)
        {
            PlayDoomDeathVfx(enemy);
            await CreatureCmd.Kill(enemy);
        }
    }

    /// <summary>
    /// 只播"灾厄处决"的死亡特效：<c>NDoomVfx</c>（死神的黑色特效 + 那声 necrobinder_doom_kill）
    /// 与屏幕覆盖层 <c>NDoomOverlayVfx</c>。这两样正是本体 <c>DoomPower</c> 里 <c>PlayVfx</c> 做的事，
    /// 我们只是**不广播 <c>Hook.AfterDiedToDoom</c>**、也不接管死亡流程。
    ///
    /// 不做的事（与本体 DoomKill 的差别，都是刻意的）：
    ///  · 不调 <c>Hook.ShouldDie</c> / <c>Monster.ShouldDisappearFromDoom</c> 那条"消失"分支；
    ///  · 因此 <c>shouldDie: false</c> —— 尸体不被卷进特效的 SubViewport，交给正常的死亡动画；
    ///  · 不设 <c>creature.DeathAnimationTask</c>（那是"消失"分支的记账）。
    /// </summary>
    private static void PlayDoomDeathVfx(Creature creature)
    {
        if (NCombatRoom.Instance?.GetCreatureNode(creature) is not { } node) return;

        NDoomVfx? vfx = NDoomVfx.Create(node.Visuals, node.Hitbox.GlobalPosition, node.Hitbox.Size, shouldDie: false);
        if (vfx != null) NCombatRoom.Instance.CombatVfxContainer.AddChildSafely(vfx);

        if (NDoomOverlayVfx.GetOrCreate() is { } overlay && !overlay.IsInsideTree())
        {
            NCombatRoom.Instance.CombatVfxContainer.AddChildSafely(overlay);
        }
    }

    /// <summary>
    /// 每场战斗开始时把阈值重置回初始值（20，升级后 30）。
    ///
    /// **必须显式重置**：DynamicVars 是挂在卡牌实例上的，实例跨战斗复用，
    /// 引擎不会替你还原（瘟疫医生那边正是利用这一点做跨战斗持久化的）。
    /// 不重置的话，这张牌会越打越强、一路带到下一场战斗。
    ///
    /// 注意重置值要按是否升级算出来，不能直接写 20——否则升级过的牌一进战斗就掉回 20。
    /// </summary>
    public override Task BeforeCombatStart()
    {
        DynamicVars[ThresholdKey].BaseValue = BaseThreshold + (IsUpgraded ? UpgradeBonus : 0m);
        return Task.CompletedTask;
    }

    /// <summary>升级：基础阈值 20 → 30。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[ThresholdKey].UpgradeValueBy(UpgradeBonus);
    }
}
