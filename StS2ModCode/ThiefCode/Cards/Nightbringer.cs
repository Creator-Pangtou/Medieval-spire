using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 黑夜使者（Nightbringer）—— 罕见能力：1 费，**每当你生成一张非黑色牌，对随机敌人造成 4（5）点伤害**。
///
/// "生成"= `CardPileCmd.AddGeneratedCardToCombat` 那条路径（详见 <see cref="NightbringerPower"/>），
/// 所以本模组里"从别人那儿拿牌"的那一整套（随机应变 / 顺手牵羊 / 一掷千金 / 暗藏危机 /
/// 一应俱全 / 备用工具 / 偷梁换柱 / 复用的捞牌不算）都会触发它 —— 这是设计意图：
/// 它奖励的正是盗贼"靠外来的牌打架"这条主轴。
///
/// 伤害的**数值写在卡上、由 power 的层数承载**（`Amount` = 每次触发的伤害），
/// 所以打出第二张会叠到 6（4）→ 8。层数不做倍率运算，只是"每次打多少"。
/// </summary>
public sealed class Nightbringer : ThiefCard
{
    /// <summary>卡面提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    public Nightbringer()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>每次触发的伤害：基础 4，升级 5（设计稿的 `4（5）`）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(4m, ValueProp.Unpowered)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //数值交给 power 的层数（Amount）——卡面与结算共用同一个 DynamicVar，不写死。
        await PowerCmd.Apply<NightbringerPower>(
            choiceContext, Owner.Creature, DynamicVars.Damage.BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：每次伤害 4 → 5（设计稿的 `4（5）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
