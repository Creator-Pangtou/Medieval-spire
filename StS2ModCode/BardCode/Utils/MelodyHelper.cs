using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Cards;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;
using StS2Mod.BardCode.Relics;
using StS2Mod.StS2ModCode;

namespace StS2Mod.BardCode.Utils;

/// <summary>
/// 旋律机制的共用查询与广播。
///
/// 「上一张打出的牌」为什么用战斗历史而不是自己存状态：
///  - 历史由引擎维护、随战斗状态同步，天然满足多人 lockstep 确定性，不需要自己造状态；
///  - 不依赖任何遗物/power 是否在场——**其他角色拿到吟游卡时同样生效**
///    （瘟疫医生那边就会把角色卡池塞进「色彩哲学家」事件，别的角色能拿到瘟疫卡）；
///  - 手牌预览（判断边框提示该不该亮）与实际打出两个时机能共用同一份查询。
///
/// **口径 = 「最近开始打出的牌」（CardPlaysStarted），不是「最近打完的牌」。**
/// 早期用的是 <c>CardPlaysFinished</c>（本体遗物 HistoryCourse 那种写法），
/// 但被引发的打出（交响曲抽出的乐曲、重复曲的复制…）是在外层那张牌的 OnPlay **内部**打完的，
/// 外层牌会**最后**写进"已完成"、把期间自动打出的牌全部顶掉 —— 玩家报过这个症状。
/// 改成"开始顺序"后，被引发的牌开始得更晚、因而才是"最近的上一张"。
/// 代价：查的时候要自己排除"正在打出的自己"（见 <see cref="GetPreviousCost"/> 的 excludePlay）。
///
/// 跨战斗不残留：CombatHistory 只在 EndCombatInternal / CombatManager.Reset 里 Clear()，
/// 战斗开始与回合开始都不清空——上一场战斗结束时已清干净，新战斗从空列表开始。
/// </summary>
public static class MelodyHelper
{
    /// <summary>
    /// 这张牌是否拥有某关键词——**本地来源**口径：初始化关键词 + AddKeyword 加上的，
    /// 减去 RemoveKeyword 去掉的。与 <see cref="Cards.BardCard"/> 里的同名判定一致
    /// （含"升级后才获得"的关键词，不含 Hook 给的全局关键词）。
    ///
    /// 用本地来源而不是 <c>card.Keywords</c>：后者每次求值都要遍历全部战斗钩子监听者，
    /// 而"统计有几张乐曲牌"这类计数会被卡面预览反复调用。
    /// </summary>
    public static bool HasLocalKeyword(CardModel card, CardKeyword keyword)
        => card.GetKeywordsWithSources(KeywordSources.Local).Contains(keyword);

    /// <summary>
    /// 该玩家**战斗内所有牌堆**（手牌/抽牌/弃牌/消耗/结算）里带「乐曲」的牌数。
    /// 口径与游戏本体完美打击统计 Strike 牌一致（<c>PlayerCombatState.AllCards</c>）。
    /// </summary>
    public static int CountMelodyCards(Player player)
        => player.PlayerCombatState is { } state
            ? state.AllCards.Count(card => HasLocalKeyword(card, BardKeywords.Melody))
            : 0;

    /// <summary>
    /// 该玩家**最近开始打出**的那张牌的费用（不是原始费用/牌面费用）。
    /// 本场战斗还没打出过牌时返回 null。
    ///
    /// 读 <c>Resources.EnergyValue</c> 而不是 <c>EnergySpent</c>——理由见
    /// <see cref="Cards.BardCard.PlayedCost"/>：两者只在自动打出（乐曲）时不同，
    /// 那时 EnergyValue 仍是牌面费用，正是我们希望记进"上一张牌"的那个数。
    ///
    /// ⚠️ **按"开始"顺序取，不是"完成"顺序** —— 这条是 2026-09-23 改的，原因：
    /// 一张牌可能**引发别的牌被打出**（交响曲抽出乐曲→当场自动打出；重复曲的复制…），
    /// 而那些牌是在它的 <c>OnPlay</c> **内部**打完的。若按"已完成"取最后一条，
    /// 外层那张牌会在整段结束时**最后**写进列表，从而把期间自动打出的牌全部顶掉 ——
    /// 表现为"交响曲抽完牌之后，回手的摇篮曲看到的上一张是交响曲"（玩家报过）。
    /// <c>CardPlaysStarted</c> 是**开始顺序**：被引发的牌开始得更晚，于是它们才是"最近的"。
    ///
    /// <paramref name="excludePlay"/> 用来排除**正在打出的自己**（那张牌已经记进 Started 了）——
    /// 手牌预览没有"自己"，传 null 即可。注意 Started 不含"结算完了没"，所以
    /// "开始打出但还在结算中"的牌也算数，这正是我们要的语义。
    /// </summary>
    public static int? GetPreviousCost(Player player, CardPlay? excludePlay = null)
    {
        CardPlay? previous = CombatManager.Instance.History.CardPlaysStarted
            .Where(entry => entry.CardPlay != excludePlay)
            .LastOrDefault(entry => entry.CardPlay.Card.Owner == player)
            ?.CardPlay;

        return previous?.Resources.EnergyValue;
    }

    /// <summary>
    /// 升调 / 降调 / 落幕各结算几次：基础 1 次，每层「合奏形态」+1（可叠加）。
    /// 照瘟疫医生 MasteryHelper.GetTicks 的范式——每张卡在自己的 OnPlay 里循环消费这个次数。
    /// </summary>
    public static int GetTriggerTicks(Creature owner)
        => 1 + (owner.GetPower<BardEnsemblePower>()?.Amount ?? 0);

    /// <summary>
    /// 「加几张随机乐曲牌」这类效果该用的候选池——**吟游诗人的卡池**，而不是使用者自己的卡池。
    ///
    /// 【口径】（2026-09-27 作者定，别再改回去）**凡"生成乐曲牌"的效果一律走这里**：
    /// <c>加花</c>、<c>赋格</c>、<c>灵感</c>（power）、<c>灵感药水</c>、<c>羽毛笔</c>。
    /// 理由：这些牌 / power / 药水 / 遗物都可能落到别的角色手里（药水池是"角色池 + 共享池"的并集；
    /// 万花筒 / 棱彩宝石 / 色彩哲学家事件能把吟游牌交给别的角色；power 还可能因多人/转嫁转移），
    /// 而它们的效果写的就是"生成乐曲牌"——用了却是白板才是 bug。
    ///
    /// **例外**：<c>即兴表演</c> 刻意**不走这里**——它不是"生成乐曲"，而是"就地取材"，
    /// 取的是**使用者自己**角色会弹的牌（别的角色用它，抽的就是他自己卡池里的牌）。
    /// </summary>
    public static CardPoolModel BardPool => ModelDb.CardPool<Character.BardCardPool>();

    /// <summary>
    /// 该玩家可生成的吟游牌（战斗内过滤 → 可选再筛"拥有某关键词"）。
    /// 用的是**吟游的卡池**，与使用者的角色无关（理由见 <see cref="BardPool"/>）。
    /// </summary>
    public static List<CardModel> BardCardsFor(Player player, CardKeyword? keyword = null)
    {
        IEnumerable<CardModel> cards = CardFactory.FilterForCombat(
            BardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint));

        if (keyword is { } wanted)
        {
            cards = cards.Where(card => HasLocalKeyword(card, wanted));
        }

        return [.. cards];
    }

    /// <summary>
    /// 「乐曲」的核心行为：这张牌被抽到时**立刻自动打出**（走 <c>CardCmd.AutoPlay</c>，不扣能量）。
    ///
    /// 抽到自动打出的**唯一实现**，两条路都调它：
    ///  · 吟游自家的牌 → <see cref="Cards.BardCard.AfterCardDrawnEarly"/>（那份覆写不调 base）；
    ///  · **别的牌**（本体牌 / 别的模组的牌 / 状态牌…）→ <c>MelodyAutoPlayPatch</c>
    ///    顶掉引擎基类的空实现。
    ///
    /// 后一条是 2026-09-27 补的：原先只有 BardCard 覆写了那个钩子，于是「创作」给
    /// **非吟游卡**（比如万花筒/棱彩宝石拿来的本体牌）贴上乐曲后，词条显示正常、
    /// 抽到手却不会自动打出——表现为"乐曲不生效"。行为细节（不扣能量、仍走完整结算、
    /// 不可打出时进结算堆等）见 <see cref="Cards.BardCard.AfterCardDrawnEarly"/> 的说明。
    /// </summary>
    public static async Task AutoPlayDrawnMelody(PlayerChoiceContext choiceContext, CardModel card)
    {
        if (card.CombatState is null) return;

        // [MelodyDiag] 临时诊断（分叉复现用，定位后删除）。
#if MELODY_TRACE
        MainFile.Logger.Info(
            $"[MelodyDiag] autoStart card={card.Id.Entry} owner={card.Owner?.NetId} "
            + $"pile={card.Pile?.Type.ToString() ?? "null"} ending={CombatManager.Instance.IsOverOrEnding} "
            + $"inProgress={CombatManager.Instance.IsInProgress}");
#endif

        await AutoPlayEnergySnapshot.PlaySingle(choiceContext, card);

#if MELODY_TRACE
        MainFile.Logger.Info(
            $"[MelodyDiag] autoEnd card={card.Id.Entry} pile={card.Pile?.Type.ToString() ?? "null"} "
            + $"ending={CombatManager.Instance.IsOverOrEnding}");
#endif
    }

    /// <summary>
    /// 把一次旋律触发广播给该玩家的所有**联动方**——三侧都覆写同一个
    /// <c>OnMelodyTriggered</c>：卡牌（<see cref="BardCard.OnMelodyTriggered"/>，目前是休止符/强音/安魂曲）、
    /// power（<see cref="BardPower.OnMelodyTriggered"/>，余音绕梁）、遗物
    /// （<see cref="StS2Mod.BardCode.Relics.BardRelic.OnMelodyTriggered"/>，手鼓）。
    ///
    /// ⚠️ 必须先快照成数组再回调：回调里会移动牌（休止符从弃牌堆回手）、移除 power，
    /// 边遍历边改集合会出问题。不带出牌堆（Play）——那里的牌正在结算中。
    /// 通知顺序：牌 → power → 遗物（遗物放最后，免得它中途加的 power 影响前面的联动方）。
    /// </summary>
    public static async Task BroadcastMelodyTriggered(PlayerChoiceContext choiceContext, Player owner, CardKeyword keyword)
    {
        //两侧都先快照再回调：回调里可能移动牌（休止符从弃牌堆回手）或移除 power。
        BardCard[] cards =
        [
            .. CardPile.GetCards(owner, PileType.Hand, PileType.Draw, PileType.Discard, PileType.Exhaust)
                .OfType<BardCard>()
        ];

        BardPower[] powers = [.. owner.Creature.Powers.OfType<BardPower>()];

        //遗物侧（手鼓）：快照 `owner.Relics`（该玩家已获得的遗物，顺序 = 获得顺序，两端一致 →
        //多人下遍历顺序也确定）。放在最后通知，免得它在广播中途改的 power 影响前面的联动牌。
        BardRelic[] relics = [.. owner.Relics.OfType<BardRelic>()];

        foreach (BardCard card in cards)
        {
            await card.OnMelodyTriggered(choiceContext, keyword);
        }

        foreach (BardPower power in powers)
        {
            await power.OnMelodyTriggered(choiceContext, keyword);
        }

        foreach (BardRelic relic in relics)
        {
            await relic.OnMelodyTriggered(choiceContext, keyword);
        }
    }
}
