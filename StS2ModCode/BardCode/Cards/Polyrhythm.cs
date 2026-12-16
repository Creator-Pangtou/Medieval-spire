using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 复节奏（Polyrhythm）——1 费攻击（罕见）。
/// 造成 6（8）点伤害。**降调**、**落幕**：这张牌伤害翻倍。
///
/// 翻倍是**乘算叠加**的：降调成立翻一倍、落幕成立再翻一倍，同时成立就是 ×4；
/// 配「合奏形态」时每多结算一次就再翻一倍——因为触发次数是 <see cref="BardCard.MelodyTicks"/>，
/// 降调和落幕各按它算，所以合奏形态 1 层（ticks=2）是 ×2^(2+2) = **×16**。
/// 这与全模组"逐次结算 / 逐次广播"的口径一致。
///
/// 实现要点：
///  · 翻倍写在 <see cref="DamageMultiplicative"/> 里（引擎的乘法钩子），**不是**在 OnPlay 里乘——
///    因为 `DamageVar.UpdateCardPreview` 走的是 `Hook.ModifyDamage(..., ModifyDamageHookType.All, ...)`，
///    乘法钩子也在其中，所以**卡面数字会跟着变**，玩家能直接看到 ×2 / ×4 / ×16 后的伤害。
///  · 预览（cardPlay 为 null）用"就绪"属性（<see cref="BardCard.DownbeatReady"/> 等），
///    结算用实际判定（IsDownbeat/IsFinale）——两者口径一致，见 BardCard 的说明。
///  · 触发仍然走 TriggerDownbeat / TriggerFinale（虽然效果体是空的），
///    这样**向联动牌的广播照常发生**：休止符会照常回手、
///    余音绕梁会照常给能量。若只算倍数而不触发，这些联动会全部失灵。
/// </summary>
public sealed class Polyrhythm : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Downbeat, BardKeywords.Finale];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move)
    ];

    public Polyrhythm()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override decimal DamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (cardSource != this) return 1m;

        //⚠️ 只放大「带力量的攻击伤害」——本体 VigorPower 同款闸。
        //   附魔「腐化」的自伤也把 cardSource 记成这张牌，但它**不是** powered attack ✗
        //   （2026-10-17 作者报：复节奏的翻倍把腐化自伤一起放大了 —— 与「鼓点」那次同型，
        //   修法也照抄：凡按 cardSource 加/乘伤害的钩子，先过这道闸）。
        if (!props.IsPoweredAttack()) return 1m;

        int ticks = MelodyTicks;
        int doublings;

        if (cardPlay is null)
        {
            //卡面预览：用"就绪"属性（它们是按手牌里的当前状态算的）。
            doublings = (DownbeatReady ? ticks : 0) + (FinaleReady ? ticks : 0);
        }
        else
        {
            //实际结算：用打出时的判定。
            doublings = (IsDownbeat(cardPlay) ? ticks : 0) + (IsFinale(cardPlay) ? ticks : 0);
        }

        return doublings == 0 ? 1m : (decimal)Math.Pow(2, doublings);
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //效果体是空的——翻倍由上面的乘法钩子统一算（这样预览也算得出来）。
        //但仍然要走 Trigger*，好让"触发降调/落幕"这件事广播给联动牌。
        await TriggerDownbeat(choiceContext, cardPlay, _ => Task.CompletedTask);
        await TriggerFinale(choiceContext, cardPlay, _ => Task.CompletedTask);

        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);
    }

    /// <summary>升级：基础伤害 6 → 8。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(2m);
    }
}
