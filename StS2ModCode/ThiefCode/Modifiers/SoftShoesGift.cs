using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.ThiefCode.Modifiers;

/// <summary>
/// 软底鞋贴给手牌里那张**技能牌**的效果：**打出它时，额外获得 1 点能量**（贴几次就几点）。
///
/// 走 `AfterCardPlayed` 而不是"改费用"：设计稿写的是「使其获得：**获得e**」——
/// 是"这张牌额外产 1 点能量"，不是"这张牌便宜 1 点"。两者的差别在
/// **能量本来就够不够打出它**（改费用能救命，产能量不能），也与「巧手」「伺机待发」的减费语义分开。
///
/// 用 `PlayerCmd.GainEnergy`（**不是** `PlayerCombatState.GainEnergy`）：
/// 前者会走 `ModifyEnergyGain` 钩子链，与本体"获得能量"的口径一致。
///
/// ⓘ 次数 = 基类的 `Amount`（贴几件就几点）；卡面那行文案里的 `{Amount:energyIcons()}` 由
///   引擎的 `EnergyIconsFormatter` 渲染 —— 它的规则是 **1~3 个按次数重复图标**（"获得 ee"），
///   ≥4 才写成"4×图标"，与本体口径一致，所以这里不用自己拼图标。
///
/// ⚠️ 本 modifier 是**战斗钩子监听者**（BaseLib 把所有在场牌的 modifier 都注册进监听者集合），
/// 所以钩子首行必须早退：`cardPlay?.Card != Owner` 挡掉"别的牌被打出"。
/// </summary>
public sealed class SoftShoesGift : ToolGiftModifier
{
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //只认"被贴的那张牌被打出"，其余一律早退（见类注释）。
        if (cardPlay?.Card is not { } card || card != Owner) return;
        if (Owner?.Owner is not { } player) return;

        if (Amount <= 0) return;
        await PlayerCmd.GainEnergy(Amount, player);
    }
}
