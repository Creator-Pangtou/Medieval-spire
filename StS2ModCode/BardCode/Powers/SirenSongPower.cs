using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 靡靡之音（Siren Song）：你的每个回合开始时，所有敌人失去 **Amount** 点力量。
///
/// 「失去力量」是对本体 <c>StrengthPower</c> 应用**负数**（与副歌、琶音、摇篮曲同一写法），
/// 敌人力量可以被压到负值（负力量 = 攻击时反而掉伤害，本体的既有语义）。
///
/// 层数 = 每回合抽几点力量：卡打出时施加的 Amount 就是设计稿里那个 `2（3）`
/// （升级由卡片按 DynamicVar 施加，power 只管照数值执行）。
/// 打第二张会叠上去（Counter），于是变成每回合 4（6）点——本模组 Counter 状态的一贯口径。
///
/// 时机用 <c>AfterPlayerTurnStart</c>（与急板、灵感同一条），只处理自己那一份。
/// 引擎的回合启动顺序是「回能 → 定抽牌数 → 抽牌（乐曲在这里自动打出）→ 本钩子」，
/// 所以它在**抽牌之后**才动手；对玩法无感（敌人力量只在它出手时才被读）。
/// </summary>
public sealed class SirenSongPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        //只处理自己（多人时该钩子对每个玩家都会触发一次）。
        if (player != Owner.Player) return;
        if (Owner.CombatState is not { } combatState) return;

        //快照存活敌人：施加过程中可能有人死、战斗可能结束，边遍历边改集合会出问题。
        foreach (Creature enemy in combatState.GetOpponentsOf(Owner).Where(e => e.IsAlive).ToList())
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -Amount, Owner, null);
        }
    }
}
