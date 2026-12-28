using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace TrainerMod.Content.Powers;

/// <summary>
/// 全体进攻给的「本回合力量」。
///
/// ## 为什么不用原版 <c>TemporaryStrengthPower</c> 的子类
/// 原版（以及 BaseLib 的 <see cref="CustomTemporaryPowerModel"/>）的到期判定是
/// `participants.Contains(Owner)` —— 而**宠物不在 `participants` 里**
/// （`BeforeTurnEnd` 只传正在结束回合的玩家）。于是挂在野兽身上的"本回合力量"会永远留着。
/// 这里覆写到期判定：宠物用它的**主人**是否在 participants 里来判断。
///
/// 其余逻辑照抄 `CustomTemporaryPowerModel`：首次施加时给内层力量、层数变化时补差、回合末撤销。
/// </summary>
public sealed class AllOutAttackStrengthPower : CustomTemporaryPowerModel
{
    public override string CustomPackedIconPath => TrainerPowerIcons.PathFor(this, false);
    public override string CustomBigIconPath => TrainerPowerIcons.PathFor(this, true);
    public override string CustomBigBetaIconPath => CustomBigIconPath;
    protected override Func<PlayerChoiceContext, Creature, decimal, Creature?, CardModel?, bool, Task> ApplyPowerFunc =>
        async (ctx, creature, amount, applier, cardSource, silent) =>
            await PowerCmd.Apply<StrengthPower>(ctx, creature, amount, applier, cardSource, silent);

    public override PowerModel InternallyAppliedPower => ModelDb.Power<StrengthPower>();

    public override AbstractModel OriginModel => ModelDb.Card<Cards.AllOutAttack>();

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        var owner = Owner;
        if (owner == null || participants == null) return;

        // 宠物：用主人是否结束了这个回合来判断。
        bool ended = participants.Contains(owner)
            || (owner.PetOwner != null && participants.Contains(owner.PetOwner.Creature));

        if (!ended) return;

        if (DynamicVars.Repeat.BaseValue > 0m)
        {
            DynamicVars.Repeat.UpgradeValueBy(-1m);
            return;
        }

        Flash();
        await ApplyPowerFunc(choiceContext, owner, -Amount, owner, null, true);
        await PowerCmd.Remove(this);
    }
}
