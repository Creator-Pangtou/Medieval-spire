using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 运筹帷幄的载体：**每当预谋值达到上限，抽 <see cref="PowerModel.Amount"/> 张牌**。
///
/// ## 为什么挂在 <c>AfterPowerAmountChanged</c>
/// 预谋的当前值是一个 power（<see cref="PremeditationPower"/>），它的层数变化会广播到这个钩子。
/// 它是**整场广播**（`Hook` 会把每个生物的能力、遗物、药水、每个牌堆里的每一张牌都当监听者），
/// 所以**第一行必须早退**。
///
/// ## 三个必须自己处理的细节
///  1. **清空也走这个钩子**：`PremeditationPower.AfterCardPlayed` 打出攻击牌时是
///     `ModifyAmount(-Amount)`，也会广播（`amount &lt; 0`）→ 必须滤掉，否则"清空"会被当成触发。
///  2. **钩子不给旧值**：它在 `SetAmount` **之后**才广播，所以新值现成（`power.Amount`），
///     旧值得自己算 `新值 - 增量`。
///  3. **"刚刚达到上限"= 之前没满、现在满了**：只判 `新值 &gt;= 上限` 会在"已满时又被加值"重复触发。
///     （预谋的获得走 <see cref="Premeditation.GainAsync"/>，已满时增量为 0 不会广播，但不能指望
///     所有加值来源都这么乖 —— 所以自己比对旧值。）
///
/// ## 上限从哪来
/// 上限**不是一个 power 的层数**，而是推导出来的（角色基础值 + 遗物加成 + 本场战斗临时加成），
/// 所以问 <see cref="Premeditation.Max"/>，不要自己去读某个 power。
/// 副产物：如果上限被"提高"（打出加槽位的牌）而当前值没动，**不会触发** —— 这与设计稿写的
/// "每当预谋值**达到**上限"一致（要值真的涨上去）。
///
/// ## 重入闸
/// 抽牌可能抽到预谋牌并再次获得预谋 → 再一次进这个钩子。`_drawing` 期间直接返回，
/// 避免递归抽牌（写法照主树的 `VoodooDollPower._isReflecting`）。
/// </summary>
public sealed class StrategizePower : ThiefPower
{
    /// <summary>抽牌期间的重入闸。</summary>
    private bool _drawing;

    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每次触发的抽牌数（可叠加）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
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
        //① 整场广播，先早退。只关心"自己身上的预谋值"。
        if (power is not PremeditationPower || power.Owner != Owner) return;

        //② 只认增加。预谋清空（打出攻击牌）也是这个钩子，增量为负。
        if (amount <= 0m) return;

        //③ 抽牌重入保护。
        if (_drawing) return;
        if (Owner.Player is not { } player) return;

        int newValue = power.Amount;
        int oldValue = newValue - (int)amount;
        int max = Premeditation.Max(player);

        //④ 刚刚到达上限：之前没满、现在满了。
        if (oldValue >= max || newValue < max) return;

        _drawing = true;
        try
        {
            await CardPileCmd.Draw(choiceContext, Amount, player);
        }
        finally
        {
            _drawing = false;
        }
    }
}
