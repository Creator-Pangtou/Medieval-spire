using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 律动（Groove）——1 费攻击（罕见）。**回声**。
/// 造成 2 点伤害 2（3）次。升调：获得一张**琴音**。落幕：获得一张**琴音**。
///
/// 一张"发牌机"：打击本身很轻（2×2），真正的价值是两条旋律各塞一张琴音进手牌，
/// 而琴音是活力与韵律的来源——所以它是把伤害转化成"转速"的那一环。
/// 配合回声（打完回手）可以反复打，升调与落幕各自独立判定，
/// 条件都满足时一次能发两张。
///
/// 琴音发进**手牌**（与「滑弦」一致），**始终是普通琴音**——
/// 升级改的是**段数**（2 → 3），不再提升发出来的琴音品质。
///
/// 名字是"律动"——节奏本身开始自我循环的那股劲，正对应它一张接一张地发牌。
/// </summary>
public sealed class Groove : BardCard
{
    /// <summary>段数的 DynamicVar 键（卡面 `{Hits:diff()}` 取的就是它）。</summary>
    private const string HitsKey = "Hits";

    /// <summary>每次触发发几张琴音（固定 1 张）。</summary>
    private const int NoteCount = 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Echo, BardKeywords.Upbeat, BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move),
        new DynamicVar(HitsKey, 2m)
    ];

    /// <summary>
    /// 描述里提到「琴音」，所以挂它的卡牌悬停。发的**永远是没有升级过的琴音**
    /// （升级改的是段数，不再改琴音的品质），所以这里不传 IsUpgraded。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<LuteNote>()
    ];

    public Groove()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay)
            .WithHitCount((int)DynamicVars[HitsKey].BaseValue)
            .Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //升调：费用比上一张牌更高 → 发一张琴音。
        await TriggerUpbeat(choiceContext, cardPlay, async _ => await GiveNote(choiceContext));

        //落幕：能量正好花光 → 再发一张。
        await TriggerFinale(choiceContext, cardPlay, async _ => await GiveNote(choiceContext));
    }

    /// <summary>滑弦强制触发：升调 / 落幕都发一张琴音。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword is var k && (k == BardKeywords.Upbeat || k == BardKeywords.Finale))
        {
            await GiveNote(choiceContext);
        }
    }

    /// <summary>造一张琴音放进手牌（**永远是普通琴音**，与升级无关）。</summary>
    private async Task GiveNote(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;
        if (CombatState is not { } combatState) return;

        List<CardModel> notes = [];
        for (int i = 0; i < NoteCount; i++)
        {
            //升级不再提升琴音的品质——发的一律是普通琴音。
            notes.Add(combatState.CreateCard<LuteNote>(owner));
        }

        await CardPileCmd.AddGeneratedCardsToCombat(notes, PileType.Hand, owner);
    }

    /// <summary>升级：段数 2 → 3（伤害、发牌张数、琴音品质都不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[HitsKey].UpgradeValueBy(1m);
    }
}
