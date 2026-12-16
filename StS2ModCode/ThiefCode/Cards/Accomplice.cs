using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 共犯（Accomplice）—— 1（0）费稀有能力，**多人模式专属**。
/// 选择另一名玩家：**该玩家在本场战斗中始终拥有 2 点预谋值**。
///
/// ## 为什么"始终 2 点"是张强牌
/// 预谋的规则是「每点使**自己打出**的攻击伤害 ×(1 + 0.25×N)，打出攻击牌后**整叠清零**」
/// （见 <see cref="PremeditationPower"/>）—— 所以对队友来说，2 点是**每次攻击 +50%**：
/// 他打完一张攻击牌本该清零，被共犯的下限夹回 2，于是下一张攻击又是 +50%。
/// 非盗贼角色的预谋上限本来就是 2（<see cref="Premeditation.DefaultMax"/>），所以这个下限
/// 恰好等于"他的槽一直是满的"。
///
/// 实现分两半，都在 <see cref="AccomplicePower"/> 与其 OnPlay 里：
///  ① **起手给到 2 点**：走 `Premeditation.GainAsync`（钳上限、挂"已揭示"标记、溢出结算一条龙，
///     别自己 `PowerCmd.Apply`）；
///  ② **下限**：power 用 `TryModifyPowerAmountReceived` 把"减少"拦在 2 点 —— 不重发、不产生溢出，
///     所以不会与「暗影形态」那类"按溢出结算"的卡打架。
///
/// ## 多人专属
/// 单人跑团不出现在卡池里；场上没有第二名存活玩家时不可打（`TargetType.AnyAlly` 不含自己）。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/accomplice.png` + `big/`；
///    状态图标 `images/powers/accomplice_power.png`。
/// </summary>
public sealed class Accomplice : ThiefCard
{
    /// <summary>该玩家在本场战斗中**始终**保有的预谋值（设计稿写死 2）。</summary>
    public const int PremeditationFloor = 2;

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    public Accomplice()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.AnyAlly)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target || target.Player is not { } ally) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //① 下限载体（先挂上，再给值 —— 顺序反了的话那 2 点会被随后的消费规则吃掉）。
        await PowerCmd.Apply<AccomplicePower>(choiceContext, target, 1m, Owner.Creature, this);

        //② 立刻给到 2 点（GainAsync 会钳上限、挂"已揭示"标记，非盗贼角色的预谋槽就此现身）。
        await Premeditation.GainAsync(choiceContext, ally, PremeditationFloor);
    }

    protected override void OnUpgrade()
    {
        //升级：费用 1→0（保有的预谋值不变）。
        EnergyCost.UpgradeBy(-1);
    }
}
