using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.StS2ModCode.Utils;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 转嫁（Shift Blame）——1（0）费技能，罕见卡。
/// 将自身所有减益转移给目标敌人。消耗。只能对敌人使用（转移给队友没有意义）。
/// </summary>
public sealed class ShiftBlame : StS2Card
{
    //"不可转嫁"名单与整段转移逻辑已抽到 Utils/DebuffTransfer.cs（「承担」那张牌要反着用同一套），
    //名单的逐条理由也搬到了那里 —— 这里不再保留副本。

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public ShiftBlame()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //把自身所有减益转移给目标（名单与细节见 DebuffTransfer）。
        await DebuffTransfer.TransferAllAsync(choiceContext, from: Owner.Creature, to: target, this);
    }

    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
