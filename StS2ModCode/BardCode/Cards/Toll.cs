using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 洪钟（Toll）——2 费能力（稀有）。
/// 所有敌人获得 2（3）层**缩小**。
///
/// 「缩小」是本体已有的状态（<c>ShrinkPower</c>，来自缩身甲虫）：中招的敌人
/// 打出来的攻击伤害变低。全体一次性贴上，是把一波爆发换成一整段安全期。
///
/// 一次性效果，所以**不需要新状态**——打出时直接对每个敌人施加即可。
/// 打第二张就是再叠 2（3）层（层数叠加，效果按本体的规则走）。
///
/// 升级只加层数（2 → 3）。
/// </summary>
public sealed class Toll : BardCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<ShrinkPower>(2m)
    ];

    /// <summary>
    /// 悬停用**自定义文案**，不借本体的 <c>HoverTipFactory.FromPower&lt;ShrinkPower&gt;()</c>：
    /// 那条走 <c>PowerModel.GetDumbHoverTip</c> → 普通 <c>Description</c>，而本体的
    /// <c>SHRINK_POWER.description</c> **写死了"接下来的 3 回合内"**（本体的缩小甲虫固定施加 3 层），
    /// 我们施加的是 2（3）层，照搬会显示错误的回合数。
    /// 标注 `{Amount}` 的那条动态文案（smartDescription）又在末尾报层数，不是我们要的。
    ///
    /// 所以照「急板」的做法：标题借本体的「缩小」，说明用自己的键，只讲效果、不出现任何数字。
    /// （直接覆盖本体的本地化键也能修，但会连带改掉缩小甲虫与百科的显示，故不采用。）
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        new HoverTip(
            new LocString("powers", "SHRINK_POWER.title"),
            new LocString("powers", "STS2MOD-TOLL.shrinkHint").GetFormattedText())
    ];

    public Toll()
        : base(2, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        MedievalSpire.CardEffects.BardCoda.Entry.Toll();
        if (CombatState is not { } combatState) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        decimal amount = DynamicVars["ShrinkPower"].BaseValue;

        foreach (Creature enemy in combatState.HittableEnemies)
        {
            await PowerCmd.Apply<ShrinkPower>(choiceContext, enemy, amount, Owner.Creature, this);
        }
    }

    /// <summary>升级：缩小 2 → 3 层。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars["ShrinkPower"].UpgradeValueBy(1m);
    }
}
