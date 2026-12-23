using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 战书（War Declaration）——罕见技能：1 费。
/// 获得 4 点格挡；如果目标的意图不是攻击，将其变为攻击，再获得 10（14）点格挡。
/// 4 点**无条件**获得；目标本来就要攻击时不会改变意图，也不会获得后一段。
///
/// 「变为攻击」用的是怪物**自己的**攻击招式：从它的
/// <c>MonsterMoveStateMachine.States</c> 里按 StateId 顺序挑第一个带攻击意图的
/// <see cref="MoveState"/>，再走本体 <c>MonsterModel.SetMoveImmediate</c>——
/// 意图图标/伤害数字由引擎自己刷新，也保留本体「必须打一次」招式的原生保护
/// （<c>CanTransitionAway == false</c> 时不顶掉）。
///
/// ⚠️ **只认 `IntentType.Attack`，不含 `DeathBlow`**（2026-11-13 修）：本体的
/// `DeathBlowIntent` 只用在**自爆**招式上（瀑布巨兽 / 毒气炸弹的 `EXPLODE_MOVE`，
/// 都是先打一发再 `CreatureCmd.Kill(base.Creature)`）。原先把它也算「攻击」，
/// 战书会把瀑布巨兽直接顶到自爆 → 它下回合炸死自己、战斗直接胜利。
/// `DeathBlow` 不是"打玩家"的攻击意图，绝不能作为「变为攻击」的候选。
///
/// **只"借"这一回合**（2026-11-09）：直接 <c>SetMoveImmediate(attack)</c> 会把状态机的
/// 当前状态整个换掉，之后沿攻击招式自己的 `FollowUpState` 前进——对女王这种"开场 debuff
/// 链"型 Boss 等于把整条链永久删掉。改成先记下本回合**原本要执行的招式**（<c>NextMove</c>），
/// 用一个临时 <see cref="MoveState"/> 包住攻击（转调 `attack.PerformMove`，照
/// `Creature.StunInternal` 的写法），把它的 `FollowUpState` 指回原招式：
/// 本回合打攻击，下回合回到原招式、之后沿原链继续。原招式必须注册在状态机里；
/// 动态构造的招式（如 `STUNNED`）不在 `States` 里，指回去会在 RollMove 时抛
/// 「no valid state found」，这种情况退回旧行为。
/// </summary>
public sealed class WarDeclaration : PaladinCard
{
    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar("InitialBlock", 4m, ValueProp.Move),
        new BlockVar(10m, ValueProp.Move)
    ];

    public WarDeclaration()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 设计稿：**无条件**先获得 4 点格挡。
        await CreatureCmd.GainBlock(Owner.Creature, (BlockVar)DynamicVars["InitialBlock"], cardPlay);

        // 目标意图不是攻击时，才把这一回合的意图改成攻击，并再获得 10（14）点格挡。
        if (cardPlay.Target is not { IsAlive: true, Monster: { } monster }) return;
        if (monster.IntendsToAttack) return;

        if (monster.MoveStateMachine is { } machine)
        {
            MoveState? attack = machine.States.Values
                .OfType<MoveState>()
                //只认普通攻击；DeathBlow 是自爆招式（瀑布巨兽/毒气炸弹的 EXPLODE_MOVE），
                //把它算进来会让 Boss 直接炸死自己、白送一场胜利（见类注释）。
                .Where(state => state.Intents.Any(intent => intent.IntentType == IntentType.Attack))
                .OrderBy(state => state.StateId, StringComparer.Ordinal)
                .FirstOrDefault();
            if (attack != null)
            {
                // 本回合原本要执行的招式（还没执行）。只把"这一回合"换掉，下回合还给她。
                MoveState original = monster.NextMove;
                bool resumable =
                    machine.States.TryGetValue(original.Id, out MonsterState? registered)
                    && ReferenceEquals(registered, original);

                if (resumable)
                {
                    // 临时包装：意图用攻击招式自己的（卡面/图标即时刷新），
                    // 执行时转调攻击招式的 PerformMove（保留它的动画、音效与结算）。
                    MoveState forced = new(
                        "STS2MOD_WAR_DECLARATION_MOVE",
                        targets => attack.PerformMove(targets),
                        attack.Intents.ToArray())
                    {
                        FollowUpState = original,
                    };
                    monster.SetMoveImmediate(forced);
                }
                else
                {
                    // 动态招式（如 STUNNED）无法指回，退回旧行为：沿攻击招式自己的后续链走。
                    monster.SetMoveImmediate(attack);
                }
            }
        }

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    protected override void OnUpgrade()
        => DynamicVars.Block.UpgradeValueBy(4m);
}
