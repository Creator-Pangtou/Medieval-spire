using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Relics;

/// <summary>
/// 护目镜（Goggles）—— 盗贼专属**稀有**遗物。
/// 每当预谋值**达到上限**时，获得 4 点格挡。
///
/// ## 判定逻辑照自家「运筹帷幄」（<see cref="StrategizePower"/>）
/// 同一个钩子（<c>AfterPowerAmountChanged</c>）+ 同一套三条细节：
///  ① **整场广播，第一行早退**：只认"自己身上的预谋"（`power is PremeditationPower && power.Owner == Owner.Creature`
///     —— 遗物的 `Owner` 是 `Player`、`power.Owner` 是 `Creature`，别直接比）；
///  ② **清空也走这个钩子**（打出攻击牌时 `ModifyAmount(-Amount)`）→ `amount &lt;= 0` 必须滤掉；
///  ③ **钩子不给旧值**（在 `SetAmount` 之后才广播）→ 旧值自己算 `新值 - 增量`，
///     只认"**刚刚**达到上限"（`旧值 &lt; 上限 &amp;&amp; 新值 &gt;= 上限`），
///     否则"已满时又被加值"会重复触发。
/// 上限一律问 <see cref="Premeditation.Max"/>（它是"基础值 + 遗物 + 本场临时加成"推导出来的，
/// 不是某个 power 的层数）。副产物：上限被抬高而当前值没动时**不触发** —— 与"达到上限"的字面一致。
///
/// ## 格挡口径
/// `ValueProp.Unpowered`（遗物给的格挡：不吃敏捷、也不被脆弱削减）——与医用手套 / 血铠 / 香料同一条口径。
///
/// ⚠️ 图标按 entry 推导（`goggles.png` / `goggles_outline.png` / `big/goggles.png`），目前没有图 →
/// 回退原版占位图；出图后用 `arts/make_relic_art.py` 落盘，两棵树的 images/relics/ 都要放。
/// </summary>
[Pool(typeof(ThiefRelicPool))]
public sealed class Goggles : ThiefRelic
{
    /// <summary>每次触发获得的格挡量（描述里写死的 4，与医用手套同一写法）。</summary>
    private const decimal BlockPerTrigger = 4m;

    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>描述里提到「预谋」→ 挂关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    public override async Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        //① 整场广播，先早退；② 只认增加（清空是负增量）。
        //⚠️ 遗物的 Owner 是 Player，而 power.Owner 是 Creature —— 比的是 Owner.Creature。
        if (power is not PremeditationPower || power.Owner != Owner.Creature) return;
        if (amount <= 0m) return;

        //③ 旧值自己算（钩子在 SetAmount 之后才广播）；只认"刚刚达到上限"。
        int newValue = power.Amount;
        int oldValue = newValue - (int)amount;
        int max = Premeditation.Max(Owner);
        if (oldValue >= max || newValue < max) return;

        Flash();
        //Unpowered = 遗物给的格挡：不吃敏捷加成，也不被脆弱削减（同医用手套）。
        await CreatureCmd.GainBlock(Owner.Creature, BlockPerTrigger, ValueProp.Unpowered, null);
    }
}
