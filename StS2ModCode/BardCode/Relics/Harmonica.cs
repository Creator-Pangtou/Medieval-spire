using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 口琴（Harmonica）——吟游诗人的普通遗物。
/// 战斗开始时，获得 3 层「活力」与 3 层「韵律」。
///
/// 开场的两发"子弹"：活力加在下一张攻击上、韵律加在下一张能获得格挡的牌上，
/// 于是第一回合随手打两张牌就能吃到 +2 —— 鼓励开局先铺垫、而不是硬撞。
/// 层数取 3（琴音曾给 2 层，2026-10-30 起改为 1 层；口琴保持更厚的手感，2026-11-18 从 2 提到 3）。
///
/// 施加走**本体的活力 + 本模组的韵律**两个 power：
///  · 活力 = 原版 <c>VigorPower</c>（攻击伤害 +Amount，结算后整叠消耗）；
///  · 韵律 = <see cref="CadencePower"/>（格挡 +Amount，同款结算后整叠消耗）。
/// 两者都按"层数"叠加，连续两场战斗各给各的、互不残留（power 每场战斗重建）。
///
/// 与「羽毛笔」「古琴」同类：**战斗开始时一次性触发**，所以用 <c>BeforeCombatStart</c>
/// （反编译确认过：它在 <c>PopulateCombatState</c> 之后跑，玩家的 power 列表已就绪，
/// 此刻施加的 buff 会一直留到第一回合）。
///
/// 描述里的层数走 <c>{VigorPower}</c> / <c>{CadencePower}</c> 占位符（名字 = PowerVar 的泛型类名），
/// 所以改数值只动 <see cref="ChargesAtCombatStart"/> 一处，文案跟着变。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class Harmonica : BardRelic
{
    /// <summary>战斗开始时给的层数（活力与韵律各这么多）。</summary>
    private const decimal ChargesAtCombatStart = 3m;

    /// <summary>两种效果都是"下一张牌"型 buff，各挂一条说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    /// <summary>描述里的 {VigorPower} / {CadencePower} 取自这里。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(ChargesAtCombatStart),
        new PowerVar<CadencePower>(ChargesAtCombatStart)
    ];

    /// <summary>普通：进战利品池按 50% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Common;

    public override async Task BeforeCombatStart()
    {
        Flash();

        //遗物没有卡牌来源，最后一个参数传 null（层数 >0，不会被 Apply 流程跳过）。
        //两个 Apply 串行 await，无并发问题；choiceContext 用 ThrowingPlayerChoiceContext
        //（战斗开场没有真实的选择上下文，同 Dropper/本体的开局效果写法）。
        var choiceContext = new ThrowingPlayerChoiceContext();

        await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature,
            DynamicVars["VigorPower"].BaseValue, Owner.Creature, null);

        await PowerCmd.Apply<CadencePower>(choiceContext, Owner.Creature,
            DynamicVars["CadencePower"].BaseValue, Owner.Creature, null);
    }
}
