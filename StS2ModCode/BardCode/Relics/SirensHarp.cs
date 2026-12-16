using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Character;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 塞壬竖琴（Siren's Harp）——吟游诗人的**罕见**遗物。
/// 战斗开始时，所有敌人失去 1 点力量（力量可被压到负值——负力量 = 敌人攻击反而掉伤害，本体既有语义）。
///
/// 【写法对照】
///  · 触发时机与目标集合照本模组的「投药器」（Dropper，同一 <c>BeforeCombatStart</c> 钩子、
///    已在游戏内验证）：遍历 <c>Side == Enemy &amp;&amp; IsAlive</c>（含爪牙），逐个施加。
///  · 「失去力量」的口径与「靡靡之音」（<see cref="Powers.SirenSongPower"/>）**逐字一致**：
///    对本体 <c>StrengthPower</c> 应用**负数**（副歌、琶音、摇篮曲同款）。
///  · 效果形态对应本体遗物「红面具」（战斗开始时给所有敌人挂虚弱），只是换成给敌人扣力量。
///
/// 与「靡靡之音」的关系：那张卡是**每回合**扣，本遗物只在**开场**扣一次——同一主题的
/// 常驻与即时两版（塞壬的琴声在开战时响一次就够敌人犯迷糊了）。
///
/// 层数走 <c>{StrengthPower}</c> 占位符，改数值只动 <see cref="StrengthLoss"/> 一处。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class SirensHarp : BardRelic
{
    /// <summary>开场让所有敌人失去的力量。</summary>
    private const decimal StrengthLoss = 1m;

    /// <summary>描述里的 {StrengthPower} 取自这里。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(StrengthLoss)
    ];

    /// <summary>描述里提到力量，挂它的说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    /// <summary>罕见：进战利品池按 33% 掷骰（2026-09-26 由稀有下调）。</summary>
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    public override async Task BeforeCombatStart()
    {
        Flash();

        if (Owner.Creature?.CombatState is not { } combatState) return;

        //先快照成 List 再遍历：施加过程中可能有人死、战斗可能结束（Dropper 同款防呆）。
        List<Creature> enemies =
            [.. combatState.Creatures.Where(c => c.Side == CombatSide.Enemy && c.IsAlive)];

        foreach (Creature enemy in enemies)
        {
            //负数 = 失去力量；遗物没有卡牌来源，最后一个参数传 null。
            await PowerCmd.Apply<StrengthPower>(new ThrowingPlayerChoiceContext(), enemy,
                -DynamicVars["StrengthPower"].BaseValue, Owner.Creature, null);
        }
    }
}
