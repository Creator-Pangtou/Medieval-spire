using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Utils;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 十字吊坠（Cross Pendant）——圣骑士的**起始遗物**（Starter 稀有度）。
///
/// 2026-11-07 设计稿重构后，荣耀的"获得/失去"被动从关键词本体搬到了**这件遗物**上：
///   · **完全抵挡住敌人的攻击时，获得 1 层荣耀**（`DamageResult.UnblockedDamage == 0`；
///     被韧性减免到 0 也算完全抵挡；多段攻击每段分别判定）；
///   · **失去生命值时，失去 1 层荣耀**（每次掉血事件，不是按掉血量）。
///
/// 欧洛巴斯升级版（<see cref="GetUpgradeReplacement"/>）→ **圣光庇佑**
/// （<see cref="HolyLightBlessing"/>）：+2/-2 荣耀，并把荣耀范围扩到 -5..5。
///
/// 为什么放在遗物而不是 GloryPower：荣耀本身只是一条可被卡牌/其他来源改写的资源；
/// 把"挡伤攒荣耀"做成遗物被动，别的角色/事件拿到荣耀牌时不会白得这套规则。
///
/// 荣耀的增减统一走 <see cref="GloryHelper.AddAsync"/>——它在源头把层数钳在
/// [-下限, +上限]（默认 ±3，「至高无上」可翻倍）。
///
/// Starter 不进任何奖励桶，只能由 <see cref="Character.Paladin.StartingRelics"/> 显式挂载。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class CrossPendant : PaladinRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    /// <summary>欧洛巴斯之触（TouchOfOrobas）的升级替换：十字吊坠 → 圣光庇佑。</summary>
    public override RelicModel? GetUpgradeReplacement() => ModelDb.Relic<HolyLightBlessing>();

    /// <summary>悬停说明走关键词「荣耀」（荣耀层数本身还有一个可见 power 图标）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Glory)
    ];

    /// <summary>
    /// 敌人的一次攻击完全没有造成生命损失 → +1 荣耀。
    /// 逐次命中触发（多段攻击每段各一次）；韧性把伤害减到 0 时 UnblockedDamage 也是 0。
    /// </summary>
    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (Owner is not { } owner || target != owner.Creature) return;
        if (!props.IsPoweredAttack()) return;
        if (dealer == null || dealer.Side == owner.Creature.Side) return;
        if (result.UnblockedDamage > 0) return;

        await GloryHelper.AddAsync(choiceContext, owner.Creature, 1, owner.Creature, cardSource);
    }

    /// <summary>
    /// 每次失去生命 → 失去 1 层荣耀（不按掉血量，正数是治疗、忽略）。
    /// 这里没有 choiceContext，照本体惯例造 <see cref="ThrowingPlayerChoiceContext"/>。
    /// </summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (Owner is not { } owner || creature != owner.Creature) return;
        if (delta >= 0) return;

        await GloryHelper.AddAsync(
            new ThrowingPlayerChoiceContext(), owner.Creature, -1, owner.Creature, null);
    }
}
