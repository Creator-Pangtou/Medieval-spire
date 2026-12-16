using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 渐弱（Diminuendo）——0 费技能（罕见）。升级后获得保留。
/// 获得 2 点能量。这张牌在本回合获得的能量 -1（每次打出后递进递减）。
///
/// 本回合第 1 次打出给 2 点、第 2 次给 1 点、第 3 次起给 0 点——**递减只在本回合内累计**，
/// 回合结束清零。这是它作为 0 费牌的自限：不给递减的话，反复打出就是无限能量。
/// 减到 0 之后仍然可以打（只是白打），不会报错也不会卡住。
///
/// 计数用普通字段而不是 DynamicVar：它只影响结算、不需要显示在卡面上
/// （卡面固定显示 `[EE]`）。每次打出都会自增，所以要在自己回合结束时清零——
/// 用 <c>AfterSideTurnEnd</c> 并只在 <see cref="CombatSide.Player"/> 侧处理，
/// 与场上其它回合结束钩子的口径一致。
///
/// 注意 PlayerCmd.GainEnergy 是**多人同步命令**（带 Owner），不要自己改 PlayerCombatState.Energy。
/// </summary>
public sealed class Diminuendo : BardCard
{
    /// <summary>本回合第一次打出时给的能量。</summary>
    private const decimal BaseEnergy = 2m;

    /// <summary>本回合已经打出过几次——每次 -1 的累计来源。</summary>
    private int _playsThisTurn;

    public Diminuendo()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal energy = System.Math.Max(0m, BaseEnergy - _playsThisTurn);
        _playsThisTurn++;

        await PlayerCmd.GainEnergy(energy, Owner);
    }

    /// <summary>升级：获得保留（设计稿里的 `（保留）`——括号内是"升级后才获得"）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }

    /// <summary>自己回合结束时把递减计数清零。</summary>
    public override Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            _playsThisTurn = 0;
        }

        return Task.CompletedTask;
    }
}
