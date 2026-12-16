using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 琴音（Lute Note）——初始遗物「鲁特琴」每回合开始置入手牌的衍生牌。
/// 0 费技能，获得 **1 层**活力和韵律（升级也不加层）。虚无。消耗。
///
/// **升级（琴音+）额外获得两条"本回合"力量效果**：自己 +1 力量、所有敌人 -1 力量，
/// 都在回合结束时自动恢复 —— 走本体 <see cref="TemporaryStrengthPower"/> 的两个方向
/// （<see cref="LuteNoteStrengthUp"/> / <see cref="LuteNoteStrengthDown"/>）。
/// 活力与韵律**不受升级影响**：普通版和升级版都给 1 层（升级不加层，见 <see cref="OnUpgrade"/>）。
/// 「迸发」在本场战斗中会让这四个数值（活力/韵律/±力量）额外 +层数，卡面实时显示。
///
/// 衍生牌的规矩（照瘟疫医生的伤药 Remedy 模板）：
///  - CardRarity.Token + showInCardLibrary: false → 不进任何奖励池、不进图鉴；
///  - 必须继续继承角色池基类（BardCard），**不要另建 token 池**——曾有过改挂独立不注册的池
///    导致 Pool getter 抛 "not in any card pool"、hover 破图、能量图标空白的先例；
///  - 本地化仍需中英各 2 条 key。
/// </summary>
public sealed class LuteNote : BardCard
{
    /// <summary>虚无（手牌中回合结束时消耗）+ 消耗。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal, CardKeyword.Exhaust];

    /// <summary>
    /// **必须显式关掉**：战斗内"随机生成一张牌"的效果（技能药水 / 奥林酸药水 / 发现 / 白噪音…）
    /// 走的是 `CardFactory.FilterForCombat`，它的过滤条件是
    /// `CanBeGeneratedInCombat &amp;&amp; Rarity ∉ {Basic, Ancient, Event}` —— **Token 稀有度不在排除之列**。
    /// 原版 Token 靠"根本没进职业卡池"天然避开，但本牌必须挂职业池
    /// （否则 Pool 解析失败 → hover 崩、能量图标空白），所以只能在这里关掉。
    /// 与瘟疫医生「伤药」踩的是同一个坑。
    /// 不影响正常生成路径（`CombatState.CreateCard&lt;T&gt;` 直造不走过滤器）。
    /// </summary>
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>(),
        //升级后还有两条"本回合力量"效果，挂上力量说明（与摇篮曲/延缓同款）。
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(1m),
        new PowerVar<CadencePower>(1m),
        //琴音+ 的两条"本回合力量"也用 PowerVar 而不是普通 DynamicVar：
        //只有 PowerVar<T>.UpdateCardPreview 会走 Hook.ModifyPowerAmountGiven，
        //「迸发」才能把手牌里琴音+ 的这两个数字**实时**改掉（名字 = 描述里的占位符）。
        new PowerVar<LuteNoteStrengthUp>("StrengthGain", 1m),
        new PowerVar<LuteNoteStrengthDown>("StrengthLoss", 1m)
    ];

    public LuteNote()
        : base(0, CardType.Skill, CardRarity.Token, TargetType.Self, showInCardLibrary: false)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<VigorPower>(choiceContext, Owner.Creature, DynamicVars["VigorPower"].BaseValue, Owner.Creature, this);
        await PowerCmd.Apply<CadencePower>(choiceContext, Owner.Creature, DynamicVars["CadencePower"].BaseValue, Owner.Creature, this);

        //升级后追加的两条**本回合**力量效果（活力和韵律的数值不变）：
        //自己 +力量、所有敌人 -力量，两者都在回合结束时自动恢复。
        //数值走 StrengthGain/StrengthLoss 两个 PowerVar：**「迸发」在施加时**通过
        //ModifyPowerAmountGivenAdditive 把层数自动加上去（卡面预览走同一条 hook），
        //所以这里只传 BaseValue，手动再加会双算。
        if (IsUpgraded)
        {
            await PowerCmd.Apply<LuteNoteStrengthUp>(choiceContext, Owner.Creature, DynamicVars["StrengthGain"].BaseValue, Owner.Creature, this);

            if (CombatState is { } combatState)
            {
                foreach (Creature enemy in combatState.HittableEnemies)
                {
                    //传**正数**，由 power 自己按 IsPositive=false 扣成负力量（本体尖啸同款）。
                    await PowerCmd.Apply<LuteNoteStrengthDown>(choiceContext, enemy, DynamicVars["StrengthLoss"].BaseValue, Owner.Creature, this);
                }
            }
        }

        //「指挥」在场时额外抽牌——层数 = 打出的指挥张数（PowerStackType.Counter，可叠加）。
        //卡面那行"抽X张牌"由 Patches/ConductorNoteTextPatch 按同一个 Amount 补——
        //描述是给玩家看的，真正的行为在这里，两边要一起改。
        if (Owner.Creature.GetPower<ConductorPower>() is { } conductor)
        {
            await CardPileCmd.Draw(choiceContext, conductor.Amount, Owner);
        }
    }

    /// <summary>
    /// 升级**不给**活力/韵律加层 —— 它们永远是 1 层（设计稿里的"活力和韵律不变"）。
    /// 琴音+ 的全部收益是 OnPlay 里那两条"本回合力量"效果，所以这里什么都不做。
    /// </summary>
    protected override void OnUpgrade()
    {
    }
}
