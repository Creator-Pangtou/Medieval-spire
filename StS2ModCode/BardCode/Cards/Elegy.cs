using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Keywords;

using MedievalSpire.CardEffects;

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
/// 只替换斩杀演出，保留逐个 Kill 和免死判定，不广播灾厄事件。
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

            await ResolveElegy(doomed);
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

        await ResolveElegy(doomed);
    }

    private static async Task ResolveElegy(Creature[] doomed)
    {
        if (doomed.Length == 0) return;
        var scene = await CombatFlourish.TollFor(doomed);
        try
        {
            foreach (Creature enemy in doomed)
                await CreatureCmd.Kill(enemy);
        }
        finally { scene?.Invoke(); }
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
