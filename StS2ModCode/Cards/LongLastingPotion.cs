using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.StS2ModCode.Keywords;
using StS2Mod.StS2ModCode.Powers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.StS2ModCode.Compat;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 长效药（Long-Lasting Potion）——2 费能力，稀有卡。固有（升级获得）。
/// 自身的再生将不会衰减。**失去 1 点最大生命值**（2026-12-02 作者新增代价）。
/// </summary>
public sealed class LongLastingPotion : StS2Card
{
    /// <summary>描述里提到的状态/关键词的 hover 说明（2026-09-24 全面审查补齐）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>()
    ];

    public LongLastingPotion()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);
        //2026-12-02 作者新增代价：失去 1 点最大生命值。
        await EngineCompat.LoseMaxHpAsync(choiceContext, Owner.Creature, 1m, this);
        await PowerCmd.Apply<LongLastingPotionPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：获得固有词条。
        AddKeyword(CardKeyword.Innate);
    }
}
