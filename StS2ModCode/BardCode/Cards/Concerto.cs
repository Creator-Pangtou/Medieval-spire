using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 协奏（Concerto）——2 费技能（稀有）。消耗；**升级后**额外获得保留。
/// 将自身的活力和韵律转化为等层数的力量和敏捷。
///
/// 对应关系按「伤害侧 ↔ 格挡侧」配对：
///   活力（下一次攻击加伤害）→ 力量（攻击加伤害）
///   韵律（下一次格挡加成）  → 敏捷（格挡加成）
/// 两种来源各自独立判定，没有的就不转化、也不报错。
///
/// ⚠️ 设计稿写的是「（保留）」——括号内的关键词表示**升级后获得**，不是常驻。
/// 与瘟疫医生「精益求精（固有）」的写法同一约定（见 Cards/Refinement.cs）。
/// </summary>
public sealed class Concerto : BardCard
{
    /// <summary>消耗常驻；保留由升级授予（见 OnUpgrade）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>(),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public Concerto()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        var self = Owner.Creature;

        //活力 → 力量
        if (self.GetPower<VigorPower>() is { Amount: > 0 } vigor)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, self, vigor.Amount, self, this);
            await PowerCmd.Remove(vigor);
        }

        //韵律 → 敏捷
        if (self.GetPower<CadencePower>() is { Amount: > 0 } cadence)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, self, cadence.Amount, self, this);
            await PowerCmd.Remove(cadence);
        }
    }

    /// <summary>升级：获得「保留」（设计稿里的 `（保留）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
