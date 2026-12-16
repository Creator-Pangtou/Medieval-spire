using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 盗贼**黑色职业牌**的基类：[Pool] 标记在此（继承链可被分析器识别），
/// 所有继承它的卡自动归入 <see cref="ThiefCardPool"/>。
/// 新建职业牌时继承这个类；新建**无色工具 token** 时继承 <see cref="ThiefTool"/>。
///
/// 与吟游的 <c>BardCard</c> 相比刻意做薄：**卡图路径与版本差异都不在这里，而在
/// <see cref="ThiefCardBase"/>**（两个并列的基类分池：本类是黑色的职业牌，
/// <see cref="ThiefTool"/> 是无色的工具 token）。本类只收"黑色职业牌专属"的规则：预谋接触标记与清空口径。
/// </summary>
[Pool(typeof(ThiefCardPool))]
public abstract class ThiefCard(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true) :
    ThiefCardBase(cost, type, rarity, target, showInCardLibrary)
{
    /// <summary>
    /// 打出**带「预谋」关键词的牌**时，给拥有者打上"本场战斗接触过预谋"的标记。
    ///
    /// 判据用**关键词**而不是"这张卡有没有加预谋"：设计规则写的是"打出**预谋牌**后显示预谋槽"，
    /// 所以将来任何新的预谋牌（哪怕它只是消耗预谋、不加预谋）都该自动生效 —— 放在基类里就自动覆盖。
    /// 盗贼本人一进战斗就显示槽，不依赖这个标记；它服务的是**其他角色**。
    ///
    /// ⚠️ 卡是 hook 监听者（`IterateHookListeners` 会把牌堆里**每一张牌**都遍历到），
    /// 所以**首行必须早退**，否则每次出牌都会对所有盗贼卡做一遍无效工作。
    /// ⚠️ 子类若覆写本方法，记得调 `base.AfterCardPlayed(...)`，否则预谋牌的标记会漏。
    /// </summary>
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay?.Card != this) return;
        if (Owner is not { } owner) return;
        if (!GetKeywordsWithSources(KeywordSources.Local).Contains(ThiefKeywords.Premeditation)) return;

        await Premeditation.UnlockAsync(choiceContext, owner);
    }

    /// <summary>
    /// 打出这张牌时，要不要**清空预谋值**。
    ///
    /// **默认 = 攻击牌清、技能/能力牌不清**（那是核心机制）。两个例外各自覆写：
    ///  · <see cref="CheapShot"/>（暗箭，攻击）→ false：写明"不会清空预谋值"；
    ///  · <see cref="Wary"/>（谨慎，技能）→ true：写明"打出后清空预谋值"。
    ///
    /// 判定点在 <see cref="Powers.PremeditationPower"/>.AfterCardPlayed —— 也就是
    /// **"规则持有方去问牌"**（本体 `ConquerorPower`/`HangPower` 都是这个套路）。
    /// 为什么不让卡自己"取消"：清空动作在 power 的钩子里，卡无法撤销别人已排入的调用。
    ///
    /// ⚠️ 非盗贼的牌（随机应变/顺手牵羊变出来的别的颜色的牌）不走这个属性，
    /// 由 power 那侧按"是不是攻击牌"判 —— 核心规则是"打出**攻击牌**后清空"，与牌来自哪个池无关。
    /// </summary>
    public virtual bool ClearsPremeditation => Type == CardType.Attack;
}
