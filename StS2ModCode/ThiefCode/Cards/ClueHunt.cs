using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 寻找线索（Clue Hunt）—— 罕见技能：1 费，获得 6（8）点**预谋**；
/// **每有 1 点超出预谋值上限，就获得 3 点格挡**（设计稿的"每超出1点预谋值上限，获得3点格挡"）。
///
/// ## 它是"满上限溢出"的补偿牌
/// 盗贼的预谋本来就会因为满上限而白扔（<see cref="Premeditation.GainAsync"/> 钳上限、超出部分丢弃）。
/// 这张牌把那份**本来会丢掉**的量换成格挡 —— 所以它的最佳时机是"预谋已经接近/顶到上限"时打，
/// 也正好和「运筹帷幄」（达到上限就抽牌）凑成一个"故意顶满"的小循环。
///
/// ## 溢出的算法（顺序很重要）
/// 溢出 = `当前值 + 本牌给的量 − 上限`，并且**必须在加预谋之前算**：
/// 加完之后当前值已经被钳成上限，再算就永远是 0 了。
/// 举例（上限 4、当前 1、本牌 6）：`1 + 6 − 4 = 3` 点溢出 → 9 点格挡；加完预谋后当前值 = 4。
///
/// ## 格挡数值：**每点溢出单独结算一次**
/// 卡面写「每超出1点，获得{Block}点格挡」——`{Block}` 是**每点的值**（固定 3），
/// 实际总量取决于打牌瞬间的溢出点数（卡面预览没有这个上下文，所以不显示总量）。
///
/// 结算用**逐点循环**（2026-10-22 作者拍板）：每次 `GainBlock(..., cardPlay)` 都把这张牌当 cardSource，
/// 于是附魔「灵巧」、多重抵御的熟练、敏捷这类**按"每次获得格挡"结算**的钩子都会**逐点**生效，
/// 与卡面「每点 {Block}」的预览口径完全一致（旧版一次性 `overflow * 3` 会让这类加成只算一次，
/// 卡面写着 3+2、实战却是 `3×N+2` ✗）。循环里传 `fast: true`，避免逐点等 0.25 秒动画。
/// </summary>
public sealed class ClueHunt : ThiefCard
{
    /// <summary>本牌给多少点预谋：基础 5，升级 6（设计稿的 `5（6）`）。</summary>
    private const string PremeditationKey = "Premeditation";

    /// <summary>每 1 点溢出换多少格挡（固定 3，不随升级变化 —— 升级只加预谋值）。</summary>
    private const decimal BlockPerOverflow = 3m;

    /// <summary>给格挡 → 声明它（引擎与「闪身」那类"能获得格挡的牌"筛选用它）。</summary>
    public override bool GainsBlock => true;

    public ClueHunt()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(PremeditationKey, 5m),
        //每点溢出的格挡：= 卡面那个 {Block}（附魔灵巧/多重抵御逐点生效的前提，见类注释）。
        new BlockVar(BlockPerOverflow, ValueProp.Move)
    ];

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        int gain = (int)DynamicVars[PremeditationKey].BaseValue;

        //⚠️ 必须在加之前算（见类注释）——加完当前值就被钳到上限了，溢出量就消失了。
        int overflow = Math.Max(0, Premeditation.Current(Owner) + gain - Premeditation.Max(Owner));

        //加预谋走统一入口（它负责钳上限与"已揭示"标记）。满上限时这一句什么也不加，但溢出格挡照给。
        await Premeditation.GainAsync(choiceContext, Owner, gain);

        if (overflow <= 0) return;

        //逐点结算（见类注释）：每次 GainBlock 都过一遍 Hook.ModifyBlock（cardSource = 本牌），
        //灵巧 / 多重抵御熟练 / 敏捷等按次数结算的加成就都逐点生效。fast：不逐点等动画。
        for (int i = 0; i < overflow; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay, fast: true);
        }
    }

    /// <summary>升级：预谋 5 → 6（设计稿的 `5（6）`）。每点溢出的格挡固定 3 不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[PremeditationKey].UpgradeValueBy(1m);
    }
}
