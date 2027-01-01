using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 炼化（Refine）——1 费攻击，稀有卡。
/// 造成 11（14）点伤害。斩杀时获得一瓶随机药水。消耗。
/// </summary>
public sealed class Refine : StS2Card
{
    public override bool CanBeGeneratedInCombat => false;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(11m, ValueProp.Move)
    ];

    /// <summary>描述里的「斩杀」是原版关键字（Fatal）——补关键字悬停。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Fatal)
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Refine()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;
        if (Owner.Creature.CombatState?.RunState is not { } runState) return;

        //Fatal（斩杀）语义：幻象爪牙/傀儡等"死亡不触发斩杀"的目标不计入（与原版 Feed 同款判定）。
        bool shouldTriggerFatal = target.Powers.All(p => p.ShouldOwnerDeathTriggerFatal());

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //斩杀（本次伤害击杀目标）→ 获得随机药水；药水槽满则不获得。
        if (shouldTriggerFatal && attack.Results.SelectMany(r => r).Any(r => r.WasTargetKilled))
        {
            //药水流口径同原版：CombatPotionGeneration（见 BatchBrew 注释）。
            await PotionHelper.GiveRandomPotion(Owner, runState.Rng.CombatPotionGeneration);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 11→14。
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
