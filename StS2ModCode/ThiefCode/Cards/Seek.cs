using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 寻觅（Seek）——罕见能力：**战斗结束后，你的卡牌奖励会额外包含一张其他颜色的牌**。
/// 升级 1 费 → 0 费。层数可叠加（打出两张 = 每次奖励多两张 = 界面上一共 5 张）。
///
/// 卡是壳，逻辑分两半：<see cref="SeekPower"/>（战斗结束时把层数登记进待发账本）
/// 与 <see cref="Patches.SeekRewardPatch"/>（奖励生成时读账本、往列表里追加牌）。
/// 为什么必须拆成"跨状态的两个人"——见 <see cref="Utils.SeekRewards"/> 的类注释。
/// </summary>
public sealed class Seek : ThiefCard
{
    public Seek()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //每次打出叠 1 层 = 每次奖励多给 1 张。
        await PowerCmd.Apply<SeekPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：1 费 → 0 费（设计稿的 `1（0）费`）。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
