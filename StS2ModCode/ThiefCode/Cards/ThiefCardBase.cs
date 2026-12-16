using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 盗贼**所有**卡牌的共同基类：卡图路径 + 攻击起手式（`#if BETA` 的版本差异只收在这里）。
///
/// ## 为什么要有这一层
/// 它**不打 `[Pool]`** —— 池归属交给两个直接子类各自声明，因为盗贼树里有**两种归属**：
///  · <see cref="ThiefCard"/> → <c>ThiefCardPool</c>：**黑色**的职业牌（卡池一套齐全）；
///  · <see cref="ThiefTool"/> → <c>TokenCardPool</c>：**无色**的小工具 token（设计稿："工具属于无色牌"）。
///
/// `[Pool]` 的 `AttributeUsage(Inherited = true)` 决定了**子类会继承基类的池**，
/// 且无法用第二个 `[Pool]` 覆盖（`AllowMultiple = false`）—— 所以"两种归属"只能靠**两个并列的基类**，
/// 不能靠"一个基类 + 子类改池"。
///
/// ⚠️ **工具牌绝不能继承 <see cref="ThiefCard"/>**：本模组"非黑色"的代码口径是
/// `card is not ThiefCard`（见 <see cref="Powers.FinessePower.IsMyNonBlackCard"/>），
/// 继承它会让工具被判成黑色，与设计稿直接冲突。
/// </summary>
public abstract class ThiefCardBase(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true) :
    CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    // 卡图规格：卡面图与大图均为 25:19 横图（1000x760；500x380 也可，会被缩放）。
    // 注意：游戏实际显示的是 big/ 大图路径（CustomPortraitPath），显示窗口为横构图，
    // 竖图会两侧透明留空——所以大图也必须用横图，不能用 606x852 竖图。
    // 路径约定：ThiefMod/images/card_portraits/{卡牌名}.png（文件名取自卡牌的 Id，自动转小写）。
    //
    // ⚠️ 骨架期 images/card_portraits/ 是空的：StringExtensions 会打一条日志并回退到占位图
    // card.png / big/card.png，**卡面显示空白但不影响玩**。补卡图见 arts/make_card_art.py。
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();

    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override string BetaPortraitPath =>
        $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    /// <summary>
    /// "从这张牌打出的攻击"的统一起手式。
    ///
    /// 存在的唯一理由：**0.111 的 <c>FromCard</c> 多了一个 <c>CardPlay</c> 参数**
    /// （0.107 是单参 —— 已对照 refs/default-v0.107.1/sts2.xml 与 refs/beta-v0.111.0/sts2.xml 核实）。
    /// 全模组的攻击都走这里，参数差异就只在这一个地方处理，而不是散在每张攻击牌里各写一次 <c>#if</c>。
    ///
    /// 用法：<c>await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(t).WithHitFx(...).Execute(ctx);</c>
    ///
    /// 本轮已核实的其余 API 在两版本**签名一致**，不需要 <c>#if</c>：
    /// <c>DamageCmd.Attack(decimal)</c>、<c>CreatureCmd.GainBlock(...)</c>、<c>DynamicVar.UpgradeValueBy(decimal)</c>、
    /// <c>DamageVar/BlockVar</c> 的构造。**尚未用到但已知有差异**的两处（将来用到时也要收进本文件）：
    /// <c>GetResultPileTypeForCardPlay</c> → <c>GetResultLocationForCardPlay</c>（返回 CardLocation）、
    /// <c>CardModel.CreateDupe()</c> → <c>CreateDupe(Player)</c>；另 <c>ModifyDamageAdditive/Multiplicative</c> 在
    /// 0.111 多第 6 参 <c>CardPlay?</c>。
    ///
    /// ⚠️ **不要以为"伤害类的都只差那第 6 参"**：<c>ModifyDamageCap</c> 也变了，而且是**多第 5 参**
    /// （0.107 是 4 参，0.111 是 5 参）—— 已经用在 <see cref="Powers.StealthPower"/>（隐匿的免疫）里，
    /// 那处分叉是照着本文件的规矩写的。逐条核对的方法与完整差异表见记忆
    /// <c>sts2mod-api-20260906</c>（`ilspycmd -t MegaCrit.Sts2.Core.Models.AbstractModel &lt;dll&gt;`）。
    /// </summary>
    protected AttackCommand Attack(decimal damagePerHit, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damagePerHit);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    /// <summary>
    /// 同上，但打的是**随战斗状态动态计算**的伤害（<see cref="CalculatedDamageVar"/>——
    /// 如绞杀"每有 1 点预谋值伤害 +2"）。版本差异同样收在这一处。
    ///
    /// 用 `DynamicVars.CalculatedDamage` 而不是 `Damage.BaseValue`：引擎会按目标**逐次重算**
    /// （`AttackCommand.Execute` 里 `_calculatedDamageVar.Calculate(target)`），
    /// 且卡面预览也走同一条路，所以卡面数字与结算结果永远一致。
    /// </summary>
    protected AttackCommand Attack(CalculatedDamageVar damage, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damage);
#if BETA
        return command.FromCard(this, cardPlay);
#else
        return command.FromCard(this);
#endif
    }

    /// <summary>
    /// 「预谋」关键词的悬停说明 —— 卡面或描述里**提到预谋**的卡，把它放进 <c>ExtraHoverTips</c>。
    ///
    /// 为什么不能白嫖引擎：只有写进 <c>CanonicalKeywords</c> 的关键词才会被自动挂 hover，
    /// 描述里的 `[gold]预谋[/gold]` 只是**上色、不是链接**。所以「谋划」有（它声明了关键词），
    /// 而只是"提到预谋"的那批（绞杀/藏匿/暗箭/黑色斗篷/目光长远/运筹帷幄…）都得自己挂这一条。
    /// </summary>
    protected static IHoverTip PremeditationTip => HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation);
}
