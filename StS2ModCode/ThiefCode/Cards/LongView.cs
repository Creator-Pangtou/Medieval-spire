using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Powers;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 目光长远（Long View）——罕见能力：**预谋值上限 +2**；**每回合开始时，预谋 1**。
/// 升级后才获得**固有**（设计稿的「（固有）」= 括号内是关键词 → 升级后才获得，不是常驻。
/// 这条是工程既定口径，见 `cards_thief.md` 的括号约定）。
///
/// ## 会同时挂两个 power
///  · <see cref="PremeditationSlotsPower"/>（隐藏，2 层）—— 它本来就是为"战斗内提升上限"造的载体，
///    `Premeditation.Max` 早已把它算进上限解析里，**不用改解析器**；
///  · <see cref="LongViewPower"/>（可见，1 层）—— 每回合开始 +1 预谋。
/// 拆成两个而不是塞进同一个，是因为槽位载体是通用的（将来别的卡也能用），
/// 往上加"每回合给资源"会把它的语义搞浑。
///
/// ⚠️ 上限的加成是**本场战斗内**的（power 随战斗回收）——与遗物那种"整场游戏"的加成不同，
/// 这正是设计稿说的"卡牌 → 一场战斗内提升上限"那条路。
/// </summary>
public sealed class LongView : ThiefCard
{
    /// <summary>上限提升量（固定 2，不随升级变化 —— 升级只给固有）。</summary>
    private const decimal SlotsBonus = 2m;

    /// <summary>每回合开始获得的预谋值（固定 1）。</summary>
    private const decimal TurnStartGain = 1m;

    public LongView()
        : base(1, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>卡面提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂，只有 CanonicalVars 里的才会）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //silent: true —— 槽位载体是隐藏 power，别播"获得状态"的提示音/特效。
        await PowerCmd.Apply<PremeditationSlotsPower>(
            choiceContext, Owner.Creature, SlotsBonus, Owner.Creature, this, silent: true);

        await PowerCmd.Apply<LongViewPower>(
            choiceContext, Owner.Creature, TurnStartGain, Owner.Creature, this);
    }

    /// <summary>升级：获得固有（设计稿把 `（固有）` 写在效果行最前面）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Innate);
    }
}
