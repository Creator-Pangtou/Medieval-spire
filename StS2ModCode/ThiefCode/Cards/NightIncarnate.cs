using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 夜之化身（Night Incarnate）—— **先古**能力：1 费，**所有牌都视为非黑色牌**，并获得 2（3）点技巧。
///
/// ## 它怎么被拿到（不需要任何遗物接线）
/// 本体遗物「达弗尘封秘典」（`DustyTome`）的做法是：
/// 从**本角色卡池**里筛出 `CardRarity.Ancient` 的卡、**排除掉超越（Transcendence）那一系**
/// （`ArchaicTooth.TranscendenceCards`，千面就在那里面），然后 `NextItem` 随机挑一张。
/// 盗贼池里目前**唯一**符合的就是这张 —— 所以实际效果 = **固定给夜之化身** ✓
/// （与其它角色同一个道理：池子里只有一张就无所谓随机）。
/// ⚠️ 将来若再加第二张"非超越的先古卡"，这张就不再是必得了（那时要么接受随机、要么加补丁钉死）。
///
/// ## 它强在哪
/// "非黑色"是盗贼一整片效果的开关：技巧的加成、变装的触发、思索的能量、翻找的候选、
/// 黑夜使者的伤害、盗亦有道的升级、应有尽有的发工具 —— 全部只认一条判据
/// （<see cref="Utils.CardUsability.IsNonBlack"/>）。这条 power 让**连盗贼自己的黑色牌也算非黑色**，
/// 于是整套"外来牌体系"反过来把本家牌也罩住了。
///
/// ## 为什么它自己不带技巧层数
/// 技巧是 <see cref="FinessePower"/> 那个可见的数（与「出神入化」共用），本卡打出时按
/// 设计稿给 2（3）层；这条 power 只负责"改判据"这一件事，所以是开/关型（见它的类注释）。
/// </summary>
public sealed class NightIncarnate : ThiefCard
{
    /// <summary>打出时获得的技巧：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string FinesseKey = "Finesse";

    public NightIncarnate()
        : base(1, CardType.Power, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(FinesseKey, 2m)
    ];

    /// <summary>卡面提到「非黑色」「技巧」两个术语 + 本牌挂上的 power → 三条都手挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack),
        HoverTipFactory.FromKeyword(ThiefKeywords.Finesse)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //"所有牌都视为非黑色"（规则本体在 CardUsability.IsNonBlack，这里只挂开关）。
        await PowerCmd.Apply<NightIncarnatePower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);

        //技巧照「出神入化」那样直接加到 FinessePower 上（这是永久层数，不是本回合的借账）。
        await PowerCmd.Apply<FinessePower>(
            choiceContext, Owner.Creature, DynamicVars[FinesseKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：技巧 2 → 3（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[FinesseKey].UpgradeValueBy(1m);
    }
}
