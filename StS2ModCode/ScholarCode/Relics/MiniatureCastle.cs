using System.Collections.Generic;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 微型城堡（Miniature Castle）——学者专属**稀有**遗物：
/// **你打出的升级技能牌额外获得 2 点格挡。**
///
/// 形制照本体「微型大炮」MiniatureCannon（打出的**已升级攻击牌** +3 伤害），换成格挡侧：
/// 拦截 `ModifyBlockAdditive`，只认「自己的、已升级的、**技能牌**」的**有来源格挡**
/// （`ValueProp` 含 Move 且非 Unpowered——遗物/能力直接给的 Unpowered 格挡不吃；
/// 与微型大炮的 `IsPoweredAttack` 口径对称）。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class MiniatureCastle : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        [new DynamicVar("ExtraBlock", 2m)];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.Static(StaticHoverTip.Block)];

    public override decimal ModifyBlockAdditive(
        Creature target, decimal block, ValueProp props, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (!props.IsPoweredCardOrMonsterMoveBlock()) return 0m;
        if (cardSource is null) return 0m;
        if (!cardSource.IsUpgraded) return 0m;
        if (cardSource.Type != CardType.Skill) return 0m;
        if (cardSource.Owner != Owner) return 0m;

        return DynamicVars["ExtraBlock"].BaseValue;
    }
}
