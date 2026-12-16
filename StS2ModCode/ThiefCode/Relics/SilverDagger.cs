using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 银匕首（Silver Dagger）—— 盗贼专属**普通**遗物（进常规遗物奖励/商店/宝箱池）。
/// 每场战斗开始时，获得 1 点「技巧」。
///
/// ## 写法照本体金刚杵（Vajra）
/// 金刚杵就是"战斗开始时给 1 点力量"，钩子用的是 **`AfterRoomEntered(room)` + `room is CombatRoom`**
/// （不是 `BeforeCombatStart`）：`Flash()` 闪光 + `PowerCmd.Apply<T>(new ThrowingPlayerChoiceContext(),
/// Owner.Creature, 数值, Owner.Creature, null)`。这里逐条照抄，源只有数值不同。
///
/// ## 数值与文案同源
/// 走 `PowerVar<FinessePower>` —— `PowerVar<T>` 的键就是**类型名**（`FinessePower`），
/// 所以本地化文案里用 `{FinessePower}` 占位；改数值只动 <see cref="CanonicalVars"/> 一处。
/// hover 用 `HoverTipFactory.FromPower<FinessePower>()`（技巧是可见 power，自带图标与说明）。
///
/// ⚠️ 图标按 entry 推导（`silver_dagger.png` / `silver_dagger_outline.png` / `big/silver_dagger.png`），
/// **目前还没有图** → 游戏回退原版占位图。出图后用 `arts/make_relic_art.py` 按这几个名字落盘即可，
/// **不需要改代码**（两棵树的 images/relics/ 是独立副本，记得逐文件同步）。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class SilverDagger : ThiefRelic
{
    public override RelicRarity Rarity => RelicRarity.Common;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<FinessePower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<FinessePower>()
    ];

    /// <summary>每场战斗开始时：闪光 + 1 点技巧（照金刚杵的钩子与调用形态）。</summary>
    public override async Task AfterRoomEntered(AbstractRoom room)
    {
        if (room is not CombatRoom) return;

        Flash();
        await PowerCmd.Apply<FinessePower>(
            new ThrowingPlayerChoiceContext(), Owner.Creature,
            DynamicVars["FinessePower"].BaseValue, Owner.Creature, null);
    }
}
