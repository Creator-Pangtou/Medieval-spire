using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Character;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 圣杯（Chalice）——圣骑士专属稀有遗物（Rare）。
/// 战斗开始时，获得 2 层再生和 2 层覆甲。
///
/// 用 <c>BeforeCombatStart()</c>（无参）：这里只上 power、不弹选择，所以不受
/// "战斗前弹不出玩家选择"的限制（别在这里挑牌）。PowerCmd.Apply 需要一个
/// choiceContext，照本体同场景惯例造 <see cref="ThrowingPlayerChoiceContext"/>。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class Chalice : PaladinRelic
{
    private const decimal RegenLayers = 2m;
    private const decimal PlatingLayers = 2m;

    public override RelicRarity Rarity => RelicRarity.Rare;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<RegenPower>(),
        HoverTipFactory.FromPower<PlatingPower>()
    ];

    public override async Task BeforeCombatStart()
    {
        if (Owner is not { } owner) return;

        Flash();
        var context = new ThrowingPlayerChoiceContext();

        await PowerCmd.Apply<RegenPower>(
            context, owner.Creature, RegenLayers, owner.Creature, null);
        await PowerCmd.Apply<PlatingPower>(
            context, owner.Creature, PlatingLayers, owner.Creature, null);
    }
}
