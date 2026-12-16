using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.StS2ModCode.Keywords;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 挪动（Shift）——1 费攻击，普通卡。
/// 造成 6 点伤害；随机将 1（2）张弃牌堆中的带有[熟练]的牌加入你的手牌（2026-12-02 作者重做）。
/// 随机走 `RunState.Rng.CombatCardSelection`（多人两端一致）。
/// </summary>
public sealed class Shift : StS2Card
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6m, ValueProp.Move),
        new CardsVar(1)
    ];

    public Shift()
        : base(1, CardType.Attack, CardRarity.Common, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue).FromCard(this, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        if (Owner is not { } owner) return;

        //从弃牌堆随机挑熟练牌回手（没有候选就只打伤害）。
        List<CardModel> pool = PileType.Discard.GetPile(owner).Cards
            .Where(card => card.Keywords.Contains(PlagueDoctorKeywords.Mastery))
            .ToList();
        if (pool.Count == 0) return;

        int count = Math.Min(DynamicVars.Cards.IntValue, pool.Count);
        if (count <= 0) return;

        foreach (CardModel card in pool.TakeRandom(count, owner.RunState.Rng.CombatCardSelection).ToList())
        {
            await CardPileCmd.Add(card, PileType.Hand);
        }
    }

    protected override void OnUpgrade()
    {
        //升级：随机张数 1→2（伤害不变）。
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
