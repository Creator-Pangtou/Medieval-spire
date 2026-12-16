using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.PaladinCode.Character;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Relics;

/// <summary>
/// 银扳指（Silver Ring）——圣骑士专属罕见遗物（Uncommon）。
/// 战斗开始时，你的牌组中每有一张誓言牌，就获得 1 点力量。
///
/// 判据用 <see cref="IVowCard"/> 数 `Owner.Deck`（运行期牌组本体，不是战斗克隆）：
/// 卡池誓言牌 + 未竟之路及其全部衍生牌都实现它；「神圣之躯」「堕落之魂」没实现，
/// 天然不计入（与骑士之心同一口径）。
/// 用 <c>BeforeCombatStart()</c>（无参，只上 power、不弹选择），照「永不停歇」同款写法。
/// </summary>
[Pool(typeof(PaladinRelicPool))]
public sealed class SilverRing : PaladinRelic
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public override async Task BeforeCombatStart()
    {
        if (Owner is not { } owner) return;

        int vowCards = owner.Deck.Cards.Count(card => card is IVowCard);
        if (vowCards <= 0) return;

        Flash();
        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), owner.Creature, vowCards, owner.Creature, null);
    }
}
