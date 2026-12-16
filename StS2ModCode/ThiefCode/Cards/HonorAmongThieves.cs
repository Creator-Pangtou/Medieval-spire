using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 盗亦有道（Honor Among Thieves）—— 稀有**能力**：1 费，**每当你生成一张非黑色牌，把它升级**。
/// 升级后本牌获得**固有**（设计稿的 `（固有）`）。
///
/// 与「黑夜使者」共用同一个触发点（"生成非黑色牌"，见 <see cref="HonorAmongThievesPower"/>），
/// 只是把"打伤害"换成"升级那张牌"：随机应变 / 顺手牵羊 / 一掷千金 / 暗藏危机 / 一应俱全 /
/// 备用工具 / 偷梁换柱 生成的东西全都直接是升级版。
///
/// ⚠️ 它与「一掷千金」的升级收益**不冲突**：那张牌的升级是"多一张"（详见其类注释），
/// 而"加入的牌是否已升级"现在由本 power 单独负责 —— 两者叠加时是"多一张 + 那张也是升级版"。
/// </summary>
public sealed class HonorAmongThieves : ThiefCard
{
    /// <summary>卡面提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    public HonorAmongThieves()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<HonorAmongThievesPower>(
            choiceContext, Owner.Creature, 1m, Owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿把 `（固有）` 写在效果行最前面）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
