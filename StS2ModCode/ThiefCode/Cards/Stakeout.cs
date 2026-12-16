using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Powers;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 暗中观察（Stakeout）——罕见技能，**X 费**：给予 **1 层弱点**、**预谋 1**，并**重放 X 次**
/// （X = 这次支付的能量）。**消耗**；升级后才获得**保留**（设计稿的「（保留）」）。
///
/// 2026-10-12 作者改稿（原稿是"给予 X 层弱点 + 预谋 X"）：**每次结算的数值固定为 1+1**，
/// 放大改由**重放次数**承担 —— 打出 X 费就是结算 (X+1) 次，合计 (X+1) 层弱点 + (X+1) 点预谋。
///
/// ## 为什么"重放 X"必须走 `ModifyCardPlayCount` 钩子
/// 引擎在**出牌流程最开始**就把总次数定死了：`CardModel.OnPlayWrapper` 里
/// `playCount = await GeneratePlayCount(...)`（= `GetEnchantedReplayCount() + 1` 再过
/// `Hook.ModifyCardPlayCount`，见反编译源 352029~352038 行），然后
/// `for (i = 0; i &lt; playCount; i++)` 逐遍调 `OnPlay`。
/// 所以在 `OnPlay` 里改 `BaseReplayCount` **来不及**（这一发的次数已经定了），唯一的口子是这个钩子。
/// X 用 `ResolveEnergyXValue()` 读 —— 费用是在进这条流程**之前**扣的（`CapturedXValue` 已写好），
/// 到这里读得到。
///
/// ## X 费卡的正确写法（照本体旋风斩 / 工程内「固定音型」）
///  · 类里覆写 `HasEnergyCostX => true`，构造**传 0**（`Canonical` 会被引擎强制成 0）；
///  · 读 X 用 **`ResolveEnergyXValue()`**（含 `Hook.ModifyXValue`），别读 `CapturedXValue`
///    （不含 X 修改器）、更别读 `cardPlay.EnergySpent`（自动打出时恒为 0）；
///  · 卡面费用框引擎自己显示字面 `X`，**描述里的 X 要手写**（本体惯例，如"造成伤害 X 次"）；
///  · ⚠️ X 费牌的 `UpgradeBy` 是空操作（引擎在 `CostsX` 处提前分流）→ **升级只能改别的**，这里给保留。
///
/// ⚠️ **X=0 时仍然结算一次**（照样拿 1+1，重放 0 次）—— 这是"重放 X"的自然读法：
/// 能量买的是**额外**的次数。若要让 X=0 完全空过，在 `OnPlay` 开头加一句 `if (ResolveEnergyXValue() &lt;= 0) return;` 即可。
/// </summary>
public sealed class Stakeout : ThiefCard
{
    /// <summary>X 费声明（构造仍传 0）。</summary>
    protected override bool HasEnergyCostX => true;

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public Stakeout()
        : base(0, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    /// <summary>弱点与预谋都要 hover（两者都是卡面文案里出现的关键词/power）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakpointPower>(),
        PremeditationTip
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        //固定 1 层 + 1 点：X 不在这里放大，放大交给"重放 X 次"（见类注释）。
        await PowerCmd.Apply<WeakpointPower>(choiceContext, target, 1, Owner.Creature, this);
        await Premeditation.GainAsync(choiceContext, Owner, 1);
    }

    /// <summary>
    /// **重放 X 次**（X = 这次支付的能量）：引擎拿到的 `playCount` 基数是 1，这里 +X。
    /// ⚠️ 这条钩子对**每张牌、每个监听者**都会问一遍（`Hook.ModifyCardPlayCount` 是广播），
    /// 所以必须先挡掉"被打出的不是自己"。
    /// </summary>
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount)
    {
        if (card != this) return playCount;

        int x = ResolveEnergyXValue();
        return x > 0 ? playCount + x : playCount;
    }

    /// <summary>升级：X 费改不了费用，改成给**保留**（设计稿的「（保留）」）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
