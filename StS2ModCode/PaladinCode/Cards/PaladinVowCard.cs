using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Saves.Runs;
using StS2Mod.PaladinCode.Keywords;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 圣骑士**誓言牌**的基类。
///
/// 誓言牌就是本体的 **Quest** 卡牌：`CardType.Quest` / `CardRarity.Quest`、
/// 费用 -1、不可打出、不在任何奖励/商店池里；卡面类型字样由
/// `Patches/VowTypeLabelPatch` 覆写成「誓言」。
///
/// 每张誓言牌自带一个跨战斗/跨存档的进度计数（<see cref="Progress"/>），
/// 用于"赢得 N 场战斗后变化"这类条件；变化后换成新卡，新卡的进度从 0 开始。
/// 进度属性名加 `StS2Mod_` 前缀，避免多模组同键串档。
/// </summary>
public abstract class PaladinVowCard : PaladinCard, IVowCard
{
    private int _progress;

    protected PaladinVowCard()
        : base(-1, CardType.Quest, CardRarity.Quest, TargetType.None)
    {
    }

    /// <summary>不可打出；类型字样由补丁改为「誓言」。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Unplayable];

    /// <summary>誓言牌不会被战斗内随机造牌/药水抽出来。</summary>
    public override bool CanBeGeneratedInCombat => false;

    /// <summary>誓言牌不能被铁匠升级（它只按链式条件变化）。</summary>
    public override int MaxUpgradeLevel => 0;

    /// <summary>跨战斗进度（属性名即存档键）。</summary>
    [SavedProperty]
    public int StS2Mod_VowProgress
    {
        get => _progress;
        set
        {
            AssertMutable();
            _progress = value;
            OnVowProgressChanged();
        }
    }

    /// <summary>
    /// 进度变化后的钩子（读档恢复时也会走）。子类可据此刷新卡面 DynamicVar，
    /// 例如「磨炼」的剩余胜利场数。
    /// </summary>
    protected virtual void OnVowProgressChanged()
    {
    }

    /// <summary>这张牌当前是否在**牌组**里（而不是战斗克隆）。</summary>
    protected bool IsInDeck => Pile?.Type == PileType.Deck;

    /// <summary>
    /// 紧接着的这一次「战斗胜利」不计入进度。由上一张誓言牌在
    /// `AfterCombatEnd` 变化而来时置位——否则新牌会在同一次战斗的
    /// `AfterCombatVictory` 里立刻把这次胜利也消费掉（例如负荣耀精英胜利
    /// 会让「屠杀」当场再变成「傲慢」）。只在内存里，不写存档。
    /// </summary>
    public bool SkipVictoryThisCombat { get; set; }
}
