using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 专辑（Album）——2 费攻击（普通）。
/// 造成 10 点伤害。你每有一张**乐曲**牌，伤害 +4（6）。
/// （对标游戏本体的完美打击：那张按 Strike 牌数加伤，这张按乐曲牌数。）
///
/// 基础 10 点**不随升级变化**（设计稿里 10 后面没有括号），升级只提升每张牌的加成 4 → 6。
///
/// 加成写在 <see cref="ModifyDamageAdditive"/> 里而不是 OnPlay 里手动算——
/// 这样卡面数字才会跟着变（见项目里那条"卡面显示 = 预览路径调钩子"的约定）。
///
/// 统计范围与完美打击一致：<c>PlayerCombatState.AllCards</c>，即战斗内所有牌堆
/// （手牌/抽牌/弃牌/消耗）。所以打出去之后这张牌自己在弃牌堆里，只影响后续再次打出。
/// </summary>
public sealed class Album : BardCard
{
    private const string BonusKey = "Bonus";

    /// <summary>
    /// 描述里提到「乐曲」，但这张牌**自己不拥有**该关键词——它只是按乐曲牌数量加伤。
    /// 所以只挂 hover，不写进 CanonicalKeywords：一旦它成了乐曲牌，
    /// 就会自己给自己加伤、还会被别的效果当成乐曲牌抽出来。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(10m, ValueProp.Move),
        new DynamicVar(BonusKey, 4m)
    ];

    public Album()
        : base(2, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    /// <summary>
    /// 每有一张乐曲牌就加一层加成（统计口径见 <see cref="MelodyHelper.CountMelodyCards"/>）。
    ///
    /// 另外要补算一种"现在还没到手、但打出去就会有"的情况：「创作」的充能还挂着时，
    /// 这张专辑一旦打出就会在 BeforeCardPlayed 拿到乐曲，于是**会把自己也数进去**。
    /// 卡面是在手牌里算的，那时还没贴上，所以不补这一张的话，预览会比实际少 4（6）。
    ///
    /// 补的时候要挡住"已经拥有乐曲"的情形——真正打出时 BeforeCardPlayed 已经贴好了，
    /// 那时 <c>HasLocalKeyword</c> 为真，这个分支不会重复加。所以同一段代码在
    /// 预览和结算两个阶段都是对的。
    /// </summary>
#if BETA
    /// <summary>beta（0.111）：伤害钩子多了第 6 参 <c>CardPlay?</c>，签名照改（本体不需要它）。</summary>
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
#else
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
#endif
    {
        if (cardSource != this) return 0m;
        //只认"正经的攻击伤害"：附魔「腐化」的自伤也带着这张牌当 cardSource（且带 Unpowered），
        //不加这道闸的话自伤会连带吃满乐曲加成。详见 Beat.cs 里的同款说明。
        if (!props.IsPoweredAttack()) return 0m;
        if (Owner is not { } owner) return 0m;
        if (dealer != owner.Creature) return 0m;

        int count = MelodyHelper.CountMelodyCards(owner);

        if (!MelodyHelper.HasLocalKeyword(this, BardKeywords.Melody)
            && owner.Creature.GetPower<CompositionPower>() is { Amount: > 0 })
        {
            count++;
        }

        return DynamicVars[BonusKey].BaseValue * count;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //只传基础值——加成由上面的 ModifyDamageAdditive 给出（写在钩子里卡面才会同步）。
        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    protected override void OnUpgrade()
    {
        DynamicVars[BonusKey].UpgradeValueBy(2m);
    }
}
