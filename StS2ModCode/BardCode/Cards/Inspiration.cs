using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 灵感（Inspiration）——1 费能力（罕见）。
/// 回合开始时，在抽牌堆中添加一张随机**乐曲**牌。升级后：那张牌是**升级过的**。
/// **可叠加**（2026-10-04 起）：每多打一张，每回合就多塞一张（层数在状态栏显示）。
///
/// 实现在 <see cref="InspirationPower"/> 里（含候选池的取法与"桥段不在候选之列"的原因）。
/// 卡牌这边只负责把"升级状态"交给 power——因为升级效果是**产出物升级**，
/// 不是这张牌自己的数值，power 需要一个地方存这个开关。
/// </summary>
public sealed class Inspiration : BardCard
{
    /// <summary>
    /// 描述里提到「乐曲」，但这张牌**自己不拥有**该关键词（它只是产出乐曲牌），
    /// 所以只挂 hover，不写进 CanonicalKeywords——否则灵感自己会变成乐曲牌、
    /// 被抽到时自动打出。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Melody)
    ];

    public Inspiration()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<InspirationPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        //升级效果：此后产出的乐曲牌都是升级过的。
        //⚠️ 用 |= 而不是 =：灵感现在**可叠层**，后打出的普通版不该把先前升级版的效果降级。
        if (Owner.Creature.GetPower<InspirationPower>() is { } power)
        {
            power.GrantsUpgraded |= IsUpgraded;
        }
    }
}
