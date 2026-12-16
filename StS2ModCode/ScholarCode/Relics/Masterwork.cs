using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Cards;
using StS2Mod.ScholarCode.Character;

namespace StS2Mod.ScholarCode.Relics;

/// <summary>
/// 大师著作（Masterwork）——学徒典籍的**欧洛巴斯升级版**（Starter 稀有度）：
/// **每场战斗开始时，将 3 张「书签」加入你的手牌。**
///
/// 接线：<see cref="ApprenticeTome.GetUpgradeReplacement"/> 返回本卡，
/// BaseLib 的 `TouchOfOrobas.GetUpgradedStarterRelic` 读到后替换初始遗物。
/// 不进任何奖励桶，只能这样获得。
///
/// 图标走基类按类名推导的 `masterwork*.png`（2026-11-29 美术已接入；此前暂借学徒典籍图的
/// 三个 override 已删除）。
/// </summary>
[Pool(typeof(ScholarRelicPool))]
public sealed class Masterwork : ScholarRelic
{
    private const int Bookmarks = 3;

    public override RelicRarity Rarity => RelicRarity.Starter;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        [HoverTipFactory.FromCard<BookmarkToken>()];

    public override async Task BeforeHandDraw(
        Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (Owner is not { } owner || player != owner) return;
        if (player.PlayerCombatState is not { TurnNumber: 1 }) return;

        Flash();
        for (int i = 0; i < Bookmarks; i++)
        {
            CardModel generated = combatState.CreateCard(ModelDb.Card<BookmarkToken>(), owner);
            await CardPileCmd.AddGeneratedCardToCombat(
                generated, PileType.Hand, owner, CardPilePosition.Bottom);
        }
    }
}
