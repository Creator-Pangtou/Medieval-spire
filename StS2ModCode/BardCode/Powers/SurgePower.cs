using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Cards;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 迸发（Surge）：本场战斗中，你的**琴音**（<see cref="LuteNote"/>）的数值额外 +Amount。
///
/// ## 为什么用 ModifyPowerAmountGivenAdditive
///  · 卡面：<c>PowerVar&lt;T&gt;.UpdateCardPreview</c> 调的就是 <c>Hook.ModifyPowerAmountGiven</c>
///    （反编译 <c>PowerVar&lt;T&gt;.UpdateCardPreview</c>），所以手牌里的琴音会**实时**显示加成后的数值；
///  · 实战：<c>PowerCmd.Apply</c> / <c>ModifyAmount</c> 施加 power 时走**同一个** hook，
///    所以实际给的层数与卡面一致——OnPlay 里只传 BaseValue，别再手动加。
///
/// 只认"琴音施加的四类 power"：活力 / 韵律 / 琴音+ 的本回合力量（<see cref="LuteNoteStrengthUp"/>）
/// 与对敌方的力量削减（<see cref="LuteNoteStrengthDown"/>）。
/// 判据里的 `cardSource is LuteNote` 保证**变奏曲回合末给的活力/韵律、遗物等其它来源不吃加成**。
///
/// `giver != Owner` 早退：多人下队友的琴音、盗贼偷走复制出来的琴音都不吃你的迸发。
///
/// 加算钩子挂在**单实例 power** 上，不存在"牌堆里 N 张同名牌 = 2^N"的乘算陷阱
/// （那个陷阱只属于挂在卡牌模型上的**乘法**钩子）。
///
/// 层数（<c>PowerStackType.Counter</c>）= 打出的迸发张数。
/// </summary>
public sealed class SurgePower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>沿用旧「变奏曲」的图标（VariationsPower 已删除、图还在；2026-10-30 作者确认）。</summary>
    public override string CustomPackedIconPath =>
        "res://StS2Mod/images/powers/variations_power.png";

    public override string CustomBigIconPath =>
        "res://StS2Mod/images/powers/big/variations_power.png";

    public override decimal ModifyPowerAmountGivenAdditive(PowerModel power, Creature giver,
        decimal amount, Creature? target, CardModel? cardSource)
    {
        if (Amount <= 0) return 0m;
        if (giver != Owner) return 0m;
        if (cardSource is not LuteNote) return 0m;

        return power is VigorPower or CadencePower or LuteNoteStrengthUp or LuteNoteStrengthDown
            ? Amount
            : 0m;
    }
}
