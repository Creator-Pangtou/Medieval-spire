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
/// 圣光庇佑（Blessing of the Holy Light）——十字吊坠的**欧洛巴斯升级版**（Starter 稀有度）。
///
/// 由 <see cref="CrossPendant.GetUpgradeReplacement"/> 接入欧洛巴斯之触（TouchOfOrobas），
/// 获得时替换掉十字吊坠。效果：
///   · 完全抵挡住敌人的攻击时，获得 **2 层荣耀**（多段每段判定）；
///   · 失去生命值时，失去 **2 层荣耀**；
///   · 战斗开始时把荣耀上限/上限各 +2（默认 ±3 → **±5**，与其它上下限修改叠加）。
///
/// 上限/下限走 <see cref="GloryHelper.AddCap"/> / <see cref="GloryHelper.AddFloor"/>
/// （战斗内数据，按 CombatState 作用域，不挂 power），
/// 所以每场战斗都会重新按「默认 3 + 2」算，不会跨战斗累积。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class HolyLightBlessing : PaladinRelic
{
    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Glory)
    ];

    /// <summary>每场战斗开始：荣耀范围 ±3 → ±5（+2；与神圣之躯/至高无上等叠加）。</summary>
    public override Task BeforeCombatStart()
    {
        if (Owner is not { } owner) return Task.CompletedTask;

        GloryHelper.AddCap(owner.Creature, 2);
        GloryHelper.AddFloor(owner.Creature, 2);
        return Task.CompletedTask;
    }

    /// <summary>完全抵挡一次敌人攻击 → +2 荣耀（逐段判定，与十字吊坠同口径）。</summary>
    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result,
        ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (Owner is not { } owner || target != owner.Creature) return;
        if (!props.IsPoweredAttack()) return;
        if (dealer == null || dealer.Side == owner.Creature.Side) return;
        if (result.UnblockedDamage > 0) return;

        await GloryHelper.AddAsync(choiceContext, owner.Creature, 2, owner.Creature, cardSource);
    }

    /// <summary>每次失去生命 → -2 荣耀（不按掉血量）。</summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (Owner is not { } owner || creature != owner.Creature) return;
        if (delta >= 0) return;

        await GloryHelper.AddAsync(
            new ThrowingPlayerChoiceContext(), owner.Creature, -2, owner.Creature, null);
    }
}
