using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 疫病打击（Plague Strike）——1 费攻击，普通卡。
/// 造成 5（7）点伤害（2026-12-02 +1），给予等量于所造成伤害的疫病。
/// 伤害口径照本体无色牌「拳斗」Fisticuffs：**TotalDamage + OverkillDamage**（含被格挡的 + 过量击杀）。
/// </summary>
public sealed class PlagueStrike : StS2Card
{
    protected override HashSet<CardTag> CanonicalTags => [CardTag.Strike];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(5m, ValueProp.Move)
    ];

    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<PlaguePower>()
    ];

    public PlagueStrike()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        var attack = await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //「所造成伤害」照本体无色牌拳斗 Fisticuffs 的口径：TotalDamage + OverkillDamage
        //（被格挡的也算、过量击杀那截也算）。
        decimal plague = attack.Results.SelectMany(r => r).Sum(r => r.TotalDamage + r.OverkillDamage);
        if (plague > 0)
        {
            await PowerCmd.Apply<PlaguePower>(choiceContext, target, plague, Owner.Creature, this);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：伤害 4→6。
        DynamicVars.Damage.UpgradeValueBy(2m);
    }

}