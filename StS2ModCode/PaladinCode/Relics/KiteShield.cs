using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.PaladinCode.Powers;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 鸢形盾（Kite Shield）——圣骑士专属普通遗物（Common）。
/// 在第 3 回合开始时，获得 1 点韧性。
///
/// 判据用 `PlayerCombatState.TurnNumber == 3`（本场战斗的第 3 个玩家回合，从 1 起算），
/// 所以每场战斗最多触发一次；多人里只看拥有者自己的回合。
/// 韧性走 <see cref="TenacityPower"/>（与卡牌给的韧性同一份常驻层数）。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class KiteShield : PaladinRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(PaladinKeywords.Tenacity)
    ];

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext, Player player)
    {
        if (Owner is not { } owner || player != owner) return;
        if (player.PlayerCombatState is not { TurnNumber: 3 }) return;

        Flash();
        await PowerCmd.Apply<TenacityPower>(
            choiceContext, player.Creature, 1m, player.Creature, null);
    }
}
