using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 曼舞（Waltz）——1 费攻击（普通）。
/// 造成 2（3）点伤害 3 次。抽 1 张牌。**落幕：抽 2 张牌。**
///
/// 落幕抽的 2 张是**额外**的（基础那 1 张照抽），与其它卡的落幕写法一致。
/// 合奏形态下整段落幕重复 → 再抽 4 张。
///
/// 三连击对应"华尔兹"的三拍，命名取这个意思。
/// </summary>
public sealed class Waltz : BardCard
{
    /// <summary>攻击段数（固定 3 段，不随升级变化）。</summary>
    private const int Hits = 3;

    /// <summary>基础抽牌数。</summary>
    private const int DrawBase = 1;

    /// <summary>落幕额外抽牌数。</summary>
    private const int DrawFinale = 2;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move)
    ];

    public Waltz()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).WithHitCount(Hits).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        await CardPileCmd.Draw(choiceContext, DrawBase, Owner);

        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await CardPileCmd.Draw(choiceContext, DrawFinale, Owner);
        });
    }

    /// <summary>滑弦强制触发：落幕 = 额外抽 2 张牌。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;

        await CardPileCmd.Draw(choiceContext, DrawFinale, Owner);
    }

    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
