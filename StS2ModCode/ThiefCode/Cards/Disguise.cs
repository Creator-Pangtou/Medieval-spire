using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 变装（Disguise）——罕见技能：**本回合内，每打出一张非黑色牌，获得 1 点技巧**。**消耗**。
/// 升级 1 费 → 0 费。
///
/// 卡是壳，逻辑在 <see cref="DisguisePower"/>（回合结束自动消失）。
/// 典型用法：先打这张 0 费牌，再把随机应变/顺手牵羊/一掷千金弄来的外来牌一口气打出去，
/// 每张都给 1 点技巧 —— 而技巧正好又加强那些外来牌，是"滚雪球"的一回合。
/// </summary>
public sealed class Disguise : ThiefCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Disguise()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>
    /// 卡面同时提到「非黑色」与「技巧」两个自定义术语 → 两条都要手挂
    /// （自定义关键词不会自动挂；只有写进 `CanonicalKeywords` 的才自动）。
    /// ⚠️ 第一版漏了「技巧」（2026-10-06 用户实测发现），全卡表扫描后确认**只有这一张**漏。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack),
        HoverTipFactory.FromKeyword(ThiefKeywords.Finesse)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MedievalSpire.CardEffects.ThiefDisguise.Entry.Replay(this);
        //每次打出叠 1 层 = 每张非黑色牌给 1 点技巧。
        await PowerCmd.Apply<DisguisePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
