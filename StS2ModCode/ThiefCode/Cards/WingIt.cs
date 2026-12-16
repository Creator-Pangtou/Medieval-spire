using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Keywords;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using StS2Mod.ThiefCode.Utils;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 随机应变（Wing It）——盗贼的第二张初始卡：1 费技能，
///
/// ⚠️ **类名只能叫 WingIt，不能改回 Improvise** —— 主模组 Medieval Spire 里已经有一张吟游诗人卡
/// `StS2Mod.BardCode.Cards.Improvise`（即兴表演）。BaseLib 的模型 ID 前缀只取命名空间**首段**
/// （两棵树都是 `StS2Mod` → `STS2MOD-`），条目名只取**类名** —— 所以两者都会算出 `STS2MOD-IMPROVISE`。
/// `ModelDb.Init` 会遍历所有模型类型逐个造 canonical 实例，而 `AbstractModel` 的构造函数按 ID 判重
/// （`ModelDb.Contains` 就是查 `_contentById`），撞了就抛 `DuplicateModelException` ——
/// **表现为游戏一启动就弹错误对话框**（2026-10-02 实际踩到）。盗贼树将来要并进主模组，合并后照样撞，
/// 所以必须换名，不能指望"两个 mod 各加载各的"绕开。
/// **战斗开始时**从「其他颜色的普通卡」里三选一，**这张牌本身**变化为选中的那一张。
///
/// 它是一张"不在战斗中打出"的牌：开战时人在**抽牌堆里**就已经变成别的牌了，
/// 所以正常流程下永远不会被打出（<see cref="OnPlay"/> 不覆写）。设计稿里的
/// 「战斗开始时」不是"打出时"，别照着普通技能牌去写。
///
/// ## 为什么挂在 <see cref="BeforeHandDraw"/> 而不是 <c>BeforeCombatStart</c>
/// 设计稿写的是"战斗开始时"，字面最贴的是 <c>BeforeCombatStart</c>，**但那个钩子弹不出选择界面**：
/// 它的签名里根本没有 <c>PlayerChoiceContext</c>（`Hook.BeforeCombatStart` 只传 runState/combatState），
/// 而且此刻 `ActionExecutor` 处于 **pause** 状态（`CombatManager` 先 Pause、跑完 BeforeCombatStart 才 StartTurn、
/// Unpause 又排在 StartTurn 末尾）——在里面 await 一个玩家选择会永远等不到 action 执行，**开局软锁**。
/// 本体自己的"开战让玩家选牌"遗物（ChoicesParadox / GamblingChip）也一律不在那儿做。
///
/// <see cref="BeforeHandDraw"/> 是"开战那一下"最早**带 choiceContext**的钩子
/// （`CombatManager` 里排在第一回合抽手牌之前），本体的注释也明说"玩家选择就发生在这里"。
/// 对玩家而言观感就是"战斗一开始就弹三选一"。
///
/// ## 为什么必须是抽牌堆 + 为什么变化是临时的
/// 开战时牌组里的牌会被**克隆**进抽牌堆（`Player.PopulateCombatState`），牌组原牌留在原地。
/// 所以改抽牌堆里的克隆 = 本场战斗内变化，战斗结束 `PlayerCombatState.AfterCombatEnd` 清空战斗牌堆，
/// 自动还原，**不需要写任何"变回去"的代码**。反之若误改到牌组原牌就是永久改存档牌组
/// —— 下面的 <c>Pile?.Type != PileType.Draw</c> 那道闸就是拦这个的。
///
/// ## 多人
/// 候选走 `RunState.Rng.CombatCardGeneration`（与本体 Discovery / AttackPotion 同一条随机流）、
/// 选择走 `CardSelectCmd`（内部有 PlayerChoiceSynchronizer 同步），所以是确定性的。
/// </summary>
public sealed class WingIt : ThiefCard, ITranscendenceCard
{
    /// <summary>
    /// 「起始卡超越」的接线：本体遗物**古代之牙（`ArchaicTooth`）**把牌组里的这张起始卡
    /// 换成 <see cref="ThousandFaces"/>（千面）。
    ///
    /// **不需要写任何 Harmony 补丁** —— BaseLib 已经把这个扩展点包好了
    /// （`BaseLib.Patches.Content.ArchaicToothTranscendenceUpgradesPatch`）：它给
    /// `ArchaicTooth.TranscendenceUpgrades` 挂 postfix，遍历 `ModelDb.AllCards`，
    /// 凡是实现了 <see cref="ITranscendenceCard"/> 的卡就自动进那张映射表。
    ///
    /// ⚠️ 返回的是**canonical**卡（`ModelDb.Card<T>()`）。升级等级与附魔由古代之牙那侧负责继承
    /// （它拿到映射结果后会 `RunState.CreateCard` 克隆、再按原卡 `IsUpgraded` 补 `CardCmd.Upgrade`），
    /// 所以这里**不要**自己返回 ToMutable 或已升级的实例。
    ///
    /// 这张卡存在于牌组里，也是**欧洛巴斯事件愿意把古代之牙摆给盗贼的前提**
    /// （事件要 `ArchaicTooth.SetupForPlayer` 返回 true 才显示该选项）。
    /// </summary>
    public CardModel GetTranscendenceTransformedCard() => ModelDb.Card<ThousandFaces>();

    /// <summary>候选张数（设计稿没写，取本体「发现」类效果的惯例 3 张）。</summary>
    private const int OptionCount = 3;

    /// <summary>
    /// 本场已经选过（每张牌只弹一次）。
    ///
    /// 每张牌克隆是**各自独立的模型实例**，所以这个字段是"每张 随机应变 各记一次"——
    /// 起始卡组只有 1 张，但将来若被复制出多张，理论上每张都会各弹一次（各变各的）。
    /// </summary>
    private bool _resolved;

    /// <summary>
    /// 候选卡的稀有度门槛。设计稿写的是「普通卡牌」，对应 <see cref="CardRarity.Common"/>。
    /// </summary>
    private const CardRarity WantedRarity = CardRarity.Common;

    public WingIt()
        : base(1, CardType.Skill, CardRarity.Basic, TargetType.Self)
    {
    }

    /// <summary>
    /// 第一回合**抽手牌之前**弹三选一。见类注释：这是唯一既"贴近开战"又"弹得出界面"的时机。
    /// </summary>
    /// <summary>卡面提到「其他颜色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.OtherColor)
    ];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        // 这一串闸缺一个都会出事，逐条说明：
        if (_resolved) return;                                 // 同一张牌别弹第二次（MP 下抽牌会重入）
        if (Owner is not { } owner) return;                     // 没有主人（canonical 实例）不做
        if (player != owner) return;                            // 队友抽牌时这个钩子也会广播到自己身上
        if (owner.PlayerCombatState?.TurnNumber != 1) return;   // 只在开战那一下，别每回合都弹
        if (Pile?.IsCombatPile != true) return;                 // ★ 只动战斗克隆（抽牌堆等），绝不碰 PileType.Deck 的牌组原牌

        _resolved = true;

        // ---- 攒候选：其他角色池的普通卡（照本体 Splash 取"其他颜色"的口径，天然不含无色池）----
        // GetDistinctForCombat 内部会再过一道 FilterForCombat（CanBeGeneratedInCombat + 排除 Basic/Ancient/Event）
        // 与 FilterForPlayerCount（多人限制），并**克隆成属于该玩家的战斗卡** —— 所以这里只负责筛稀有度。
        // 随机数必须走 RunState.Rng：多人 lockstep 下自己 new 一个 Random 会让两端分叉。
        List<CardModel> candidates = CardFactory.GetDistinctForCombat(
            owner,
            owner.UnlockState.CharacterCardPools
                 .Where(pool => pool != owner.Character.CardPool)
                 .SelectMany(pool => pool.GetUnlockedCards(owner.UnlockState, owner.RunState.CardMultiplayerConstraint))
                 .Where(card => card.Rarity == WantedRarity).WhereUsable(owner),
            OptionCount,
            owner.RunState.Rng.CombatCardGeneration).ToList();

        if (candidates.Count == 0)
        {
            //只解锁了盗贼一个角色时会出现（其他颜色池为空）。不弹空界面，本场这张牌就当白板。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 随机应变找不到候选卡（其他角色的卡池为空？），本场不发生任何变化。");
            return;
        }

        // ---- 升级收益：本卡升级后，候选**全部**是已升级版本（用户拍板的口径）----
        // 照抄本体 Splash 的写法；CardCmd.Upgrade 是同步的。
        if (IsUpgraded)
        {
            foreach (CardModel candidate in candidates)
            {
                CardCmd.Upgrade(candidate);
            }
        }

        // canSkip: false —— 跳过就等于手里多一张白板，强制选一张才对玩家有利。
        CardModel? chosen = await CardSelectCmd.FromChooseACardScreen(choiceContext, candidates, owner, canSkip: false);
        if (chosen is null) return;

        //把**这张牌自己**（抽牌堆里的克隆）变成选中的那张。
        //CardCmd.Transform 会把 replacement 放进 original 原来的牌堆与位置，所以变完还在抽牌堆里，
        //接着正常抽手牌 —— 抽到的就是变身后的牌。
        await CardCmd.Transform(this, chosen);
    }
}
