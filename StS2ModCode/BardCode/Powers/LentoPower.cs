using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 慢板（Lento）：代价是**每回合少抽 Amount 张牌**；伤害那一半由 <see cref="SforzandoPower"/>
/// 承载（慢板卡打出时一并挂上，层数相同）。
///
/// 为什么伤害不写在本类里：
///  · <c>ModifyDamageMultiplicative</c> 两个游戏版本签名不同（0.111 多第 6 参 <c>CardPlay?</c>），
///    而本文件两棵树逐字节相同；
///  · 更要命的是**绝不能挂在卡上** —— 引擎对牌堆里每张牌都会乘一次（见 SforzandoPower 的注释）。
///
/// 早期版本是"每回合开始时刷新一层突强"，已废弃：那样**打出慢板的当回合吃不到翻倍**
/// （回合开始流程早就过去了）。现在突强在打出时就挂上、且"每回合前 N 张"现算，
/// 于是当回合立刻生效 —— 与本体致死性同口径。详见 <see cref="SforzandoPower"/>。
///
/// 少抽牌仍是"下回合起算"：<c>ModifyHandDraw</c> 在抽牌那一步读，打出慢板的当回合早就抽完了。
/// </summary>
public sealed class LentoPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>每回合少抽的牌数 = 层数。</summary>
    public override decimal ModifyHandDraw(Player player, decimal count)
        => player == Owner.Player ? count - Amount : count;
}
