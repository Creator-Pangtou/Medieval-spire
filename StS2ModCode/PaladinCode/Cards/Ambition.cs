using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 雄心（Ambition）——**先古卡**（<see cref="CardRarity.Ancient"/>），1 费能力。
/// 获得 10 点格挡；之后每个自己回合开始时，对所有敌人造成「当前回合数 × 5」点伤害。
/// 可叠加：每打出一张叠 5 层 <see cref="AmbitionPower"/>，打两张就是「回合数 × 10」。
///
/// 来源：达弗（Darv）的先古遗物「尘封魔典」（<c>DustyTome</c>）——
/// 它在获得时从**角色卡池**里随机挑一张 `Rarity == Ancient` 的卡（升级后放进牌组），
/// 所以这张卡只挂在本池即可被它抽到，不需要写任何额外接线。
///
/// 升级（括号内关键词）：获得**固有**。
/// </summary>
public sealed class Ambition : PaladinCard
{
    /// <summary>卡面提到格挡 → 让本体自动挂 Block 静态 hover。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(10m, ValueProp.Move),
        new DynamicVar("Stacks", 5m)
    ];

    public Ambition()
        : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        await PowerCmd.Apply<AmbitionPower>(
            choiceContext, Owner.Creature, DynamicVars["Stacks"].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Innate);
}
