using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 加倍奉还（Double Return）——罕见技能：1 费。
/// 在一回合内将你格挡住的伤害**双倍**返还给攻击者。升级后获得保留。
///
/// 参照本体储君的「倒映」（<c>Reflect</c> / <c>ReflectPower</c>）：
/// 施加一个可见的 <see cref="DoubleReturnPower"/>（Counter 1），在**自己下个回合开始**时
/// 减 1 层——所以护盾能撑过敌方回合，返还发生在敌人打你的那一下。
/// 与倒映的唯一区别是返还倍率：倒映 1 倍，本卡 2 倍。
///
/// 本体关键词是「保留」，用 <c>AddKeyword(CardKeyword.Retain)</c> 在升级时获得；
/// 卡面里不手写「保留」（原版关键词由引擎自动显示）。
/// </summary>
public sealed class DoubleReturn : PaladinCard
{
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.Static(StaticHoverTip.Block)
    ];

    public DoubleReturn()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<DoubleReturnPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    protected override void OnUpgrade()
        => AddKeyword(CardKeyword.Retain);
}
