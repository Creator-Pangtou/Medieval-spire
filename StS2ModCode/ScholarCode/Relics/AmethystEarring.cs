using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ScholarCode.Character;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 紫水晶耳环（Amethyst Earring）——学者专属**稀有**遗物：
/// **在每场战斗开始时，获得 1 点智慧。**
///
/// 形制照本体「金刚杵」Vajra：`AfterRoomEntered` 里认 `room is CombatRoom` →
/// `Flash()` + `PowerCmd.Apply<WisdomPower>(ThrowingPlayerChoiceContext, ...)`。
/// 智慧是所有法术牌蓝字数值的引擎，开战即可生效。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class AmethystEarring : ScholarRelic
{
    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<WisdomPower>("Wisdom", 1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)];

    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom) return;

        Flash();
        await PowerCmd.Apply<WisdomPower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature,
            DynamicVars["Wisdom"].BaseValue, Owner.Creature, null);
    }
}
