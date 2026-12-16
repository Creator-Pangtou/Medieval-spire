using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 余音绕梁（Lingering Echo）——3 费能力（稀有）。
/// 每当触发落幕时，获得 1 点能量，**每回合最多触发 7 次**。
/// **升级后：这张牌自己获得落幕（落幕：抽 1 张牌）。**
///
/// 那个"7 次"是每回合的额度：power 图标上显示的是**本回合还剩几次**，
/// 每触发一次减一，回合开始时刷新回 7。打第二张会挂一个**独立计数**的实例
/// （`PowerInstanceType.Instanced`，与「八分音符」同款）——所以两张牌最多 14 次/回合。
/// 详见 <see cref="Powers.LingeringEchoPower"/>。
///
/// 打出顺序与合奏形态一致：**先施加 power，再判定自己的落幕**——
/// 这样升级版本的落幕也会吃到自己刚上的余音绕梁（回 1 点能量 + 抽 1 张牌）。
///
/// 关于落幕的 hover：这张牌**基础版本不拥有**落幕关键词（升级才获得），
/// 但描述里两段都提到了它，所以手动挂一个。HoverTipFactory.FromKeyword 是带缓存的
/// （同一个关键词永远返回同一个实例），而 CardModel.HoverTips 末尾有 .Distinct()，
/// 所以升级后不会出现两份重复的落幕说明。
/// </summary>
public sealed class LingeringEcho : BardCard
{
    /// <summary>升级后自己那份落幕抽的牌数。</summary>
    private const int DrawOnFinale = 1;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(BardKeywords.Finale)
    ];

    public LingeringEcho()
        : base(3, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        await PowerCmd.Apply<LingeringEchoPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        //落幕只有升级后才拥有（设计稿里的 `（落幕：抽1张牌）`）。
        //⚠️ 必须自己门控：TriggerFinale 内部**不检查关键词**——IsFinale 只看能量是否正好花光
        //（关键词检查在预览用的 FinaleReady 那边）。不门控的话基础版本也会抽牌。
        if (!HasKeyword(BardKeywords.Finale)) return;

        await TriggerFinale(choiceContext, cardPlay, async _ =>
        {
            await CardPileCmd.Draw(choiceContext, DrawOnFinale, Owner);
        });
    }

    /// <summary>滑弦强制触发：落幕 = 抽 1 张牌（只有升级版拥有落幕，候选表也只会收升级版）。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Finale) return;

        await CardPileCmd.Draw(choiceContext, DrawOnFinale, Owner);
    }

    /// <summary>升级：获得落幕（设计稿里的 `（落幕：抽1张牌）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(BardKeywords.Finale);
    }
}
