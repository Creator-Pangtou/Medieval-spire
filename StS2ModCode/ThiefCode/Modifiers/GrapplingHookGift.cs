using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.ThiefCode.Modifiers;

/// <summary>
/// 爪钩贴给手牌里那张**攻击牌**的效果：**打出它时，额外抽 1 张牌**（贴几次就抽几张）。
///
/// 与 <see cref="SoftShoesGift"/> 同构（都是"打出被贴的牌时白拿点东西"），
/// 差别只在给的是抽牌而不是能量；次数同样取基类的 `Amount`，卡面文案写 `{Amount}`。
///
/// 抽牌走 `CardPileCmd.Draw`（会走完整抽牌流程：`ModifyHandDraw`、抽牌堆空了自动洗牌、
/// "抽到时"的钩子如乐曲自动打出 —— 别自己去牌堆搬牌）。
///
/// ⚠️ 不覆写 AddTips：本体 `StaticHoverTip` 枚举里**没有** "抽牌" 这一项
/// （只有 Channeling/Evoke/Transform/Block/Fatal/Energy/Stun/CardReward/Forge/
///   SummonDynamic/SummonStatic/ReplayDynamic/ReplayStatic/Cook），
/// 而"抽牌"本来也不需要额外解释 —— 卡面那句"抽 N 张牌"已经说完了。
/// </summary>
public sealed class GrapplingHookGift : ToolGiftModifier
{
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只认"被贴的那张牌被打出"，其余一律早退（本 modifier 是全场监听者）。
        if (cardPlay?.Card is not { } card || card != Owner) return;
        if (Owner?.Owner is not { } player) return;

        if (Amount <= 0) return;
        await CardPileCmd.Draw(choiceContext, Amount, player);
    }
}
