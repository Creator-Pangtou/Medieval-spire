using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 合奏形态（EnsembleForm）——3 费能力（稀有）。
/// 升调、降调与落幕将额外触发一次。落幕：获得 1 点力量（升级后**外加** 1 点敏捷）。
///
/// 注意升级**不再给固有**：原先的 `（固有）` 已按设计稿撤掉，升级现在只加那 1 点敏捷。
///
/// 打出顺序是刻意的（作者明确要求）：**先施加 power，再判定落幕**——
/// 这样这张牌自己的落幕会吃到自己带来的翻倍，实际得到 2 点力量和敏捷。
/// MelodyTicks 是实时读取 power 层数的，所以施加之后立刻就是 2。
///
/// 带落幕关键词还有一个作用：手牌里满足"能量正好花光"时，能量图标处会亮紫色提示环。
/// </summary>
public sealed class EnsembleForm : BardCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Finale];

    /// <summary>
    /// 描述里提到了升调/降调/落幕三者，但**只有落幕是这张牌真正拥有的关键词**
    /// （它自己会触发落幕）。升调/降调只在这里挂 hover，不能写进 CanonicalKeywords——
    /// 那会让游戏往卡面自动追加它们的效果说明文字，还会让卡框在满足条件时错误地亮橙/蓝边框。
    /// 落幕的 hover 由已声明关键词自动生成，不用重复挂。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Upbeat),
        HoverTipFactory.FromKeyword(BardKeywords.Downbeat),
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    public EnsembleForm()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //先上 power——后面 TriggerFinale 读到的 MelodyTicks 就已经含这一层了。
        await PowerCmd.Apply<BardEnsemblePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

            //敏捷只有升级版才给。
            if (IsUpgraded)
            {
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
            }
        });
    }

    /// <summary>滑弦强制触发：落幕 = 1 力量（升级版再加 1 敏捷）。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;

        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        if (IsUpgraded)
        {
            await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
        }
    }

    /// <summary>
    /// 升级：落幕**额外**给 1 点敏捷（实现在 OnPlay 里按 <c>IsUpgraded</c> 分支），
    /// 数值本身不变，所以这里什么都不做——差异靠描述的 <c>{IfUpgraded:show:...}</c> 表达。
    /// 原先是给「固有」，已按设计稿撤掉。
    /// </summary>
    protected override void OnUpgrade()
    {
    }
}
