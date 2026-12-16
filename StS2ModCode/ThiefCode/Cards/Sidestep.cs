using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 闪身（Sidestep）——普通技能：获得 4（6）点格挡。**进入弃牌堆时**，这张牌变化为随机其他颜色的
/// "可以获得格挡的牌"。**升级后**（设计稿的 `（已升级的）`）变出来那张也是**升级版**。
///
/// ## 触发口径：**只要落进弃牌堆就变身**（不论怎么进去的）
/// 设计稿写的是"进入弃牌堆时"，所以三条路都要覆盖（2026-10-05 用户明确）：
///  1. **打出后归位**：`PileType.Play` → `Discard`；
///  2. **回合结束被弃掉**：`Hand` → `Discard`；
///  3. 被弃牌效果从手牌/抽牌堆弃掉：`Hand|Draw` → `Discard`。
/// 判据因此只剩"这张牌自己、且刚从别处落进弃牌堆"，**不再需要**之前在 `OnPlay` 里记的待变身标记。
/// **消耗堆不算**（设计稿只写弃牌堆）：真被消耗掉时替换牌也会落在消耗堆里，等于白发一次变身。
///
/// ## ⚠️ 变身**不能**写在 `OnPlay` 里
/// 打出途中这张牌住在 `PileType.Play`（Limbo）堆里。如果那时 `CardCmd.Transform(this, …)`：
///  · 原牌被 `RemoveFromState()` → `Pile` 变 null；
///  · 打出流程收尾的"归位"那一段（`CardModel.OnPlayWrapper` 里 `if (pile != null && pile.Type == Play)`）
///    **整段被跳过** → **替换牌永远留在 Play 堆里没人管**（引擎里没有任何代码会再去挪它）；
///  · 同时原牌退出 hook 体系，它自己的 `AfterCardPlayed`（含基类的预谋标记）再也不会跑。
/// **不抛异常，但状态是坏的** —— 这类"看起来能跑"的坑最危险。
/// 等到 `AfterCardChangedPiles` 再动手就没事：那时归位已完成、所有 `AfterCardPlayed` 钩子也已跑完
/// （打出流程里 `Hook.AfterCardPlayed` 在归位**之前**跑，见 `CardModel.OnPlayWrapper`）。
///
/// ## 为什么不会递归/重复变身
///  · `CardCmd.Transform` 把原牌从堆里摘掉（`RemoveFromCurrentPile` → `RemoveInternal`，**不发**钩子），
///    再给**替换牌**发一次 `AfterCardChangedPiles` —— 那条被开头的 `card != this` 挡掉；
///  · 变完身 `this.Pile` 变 null，此后任何关于本牌的钩子都过不了「当前在弃牌堆里」这道闸；
///  · 弃牌堆内部的挪动（如洗牌进抽牌堆）目标堆不是弃牌堆，天然不触发。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.111/0.113/0.114 本体都有 Models.Cards.Sidestep）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效（2026-12-02 玩家 0.111 日志：整段没跑），
// 类名 Slugify 后就是 entry → 撞本体 → DuplicateModelException 直接打断启动。
// id 用 [CustomID] 钉回 STS2MOD-SIDESTEP：卡图路径（按 entry 派生）与本地化键都不变，老存档也不受影响。
[CustomID("STS2MOD-SIDESTEP")]
public sealed class ThiefSidestep : ThiefCard
{
    public override bool GainsBlock => true;

    public ThiefSidestep()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move)
    ];

    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
    }

    public override async Task AfterCardChangedPiles(CardModel card, PileType oldPileType, AbstractModel? clonedBy)
    {
        //首行早退：这是全场广播的钩子（每张牌换堆都会跑一遍所有监听者）。
        if (card != this) return;

        //只认"刚落进弃牌堆"那一次 —— 触发口径见类注释（打出归位 / 回合结束被弃 / 被效果弃掉）。
        if (Pile?.Type != PileType.Discard) return;

        //本来就在弃牌堆里再被"加一次"（重排之类）不算进入。
        if (oldPileType == PileType.Discard) return;

        if (Owner.Creature.CombatState is not { } combatState) return;

        //候选：其他颜色里**能获得格挡**的牌（`GainsBlock` 是本体自己的标记，
        //附魔「灵巧」等系统也认它；别用"是不是防御牌"那种土办法判）。
        List<CardModel> options = Owner.UnlockState.CharacterCardPools
            .Where(pool => pool != Owner.Character.CardPool)
            .SelectMany(pool => pool.GetUnlockedCards(Owner.UnlockState, Owner.RunState.CardMultiplayerConstraint))
            .Where(candidate => candidate.GainsBlock && candidate.CanBeGeneratedInCombat)
            .WhereUsable(Owner).WhereRewardable().Distinct()
            .ToList();

        if (options.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 闪身找不到候选卡（其他颜色的格挡牌池为空？），只结算格挡。");
            return;
        }

        CardModel replacement = combatState.CreateCard(
            options.TakeRandom(1, Owner.RunState.Rng.CombatCardSelection).First(), Owner);

        //设计稿的 `（已升级的）`：**升级后的闪身，变出来那张也是升级版**（2026-10-08 作者加强的升级效果）。
        //写法照「豪赌」：先 CreateCard 再造出来升级，然后才交给 Transform —— Transform 本身不会升级。
        if (IsUpgraded) CardCmd.Upgrade(replacement, CardPreviewStyle.None);

        //⚠️ 这里必须给**本体默认的** HorizontalLayout（2026-10-08 作者实机反馈：闪身变化时没有任何反馈）
        //   —— 它会挂 `NCardTransformVfx`，也就是本体那张“变化特效”。
        //   其他几张（手法 / 偷梁换柱 / 豪赌）变的是**手牌里的牌**，玩家当场看得见结果，所以保持 None；
        //   闪身是在**弃牌堆里**变的，不给特效就什么都看不到。
        await CardCmd.Transform(this, replacement, CardPreviewStyle.HorizontalLayout);
    }

    /// <summary>
    /// 升级：格挡 4 → 6（设计稿的 `4（6）`）；
    /// 另外**变出来那张也是升级版**——那一半写在 `OnPlay` 里（要看 `IsUpgraded` 才知道要不要升，
    /// 而且必须先造出来再升级，见那里的注释）。
    /// </summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Block.UpgradeValueBy(2m);
    }
}
