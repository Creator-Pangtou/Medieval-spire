using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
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
/// 千面（Thousand Faces）—— **随机应变的「先古超越版」**：1 费技能，
/// 战斗开始时从**百科里的全部先古卡**中三选一，这张牌变化为那一张（不分颜色）。
///
/// ## 它是怎么被拿到的（不是从奖励桶里抽的）
/// 本体有一套"起始卡超越"机制：遗物 **古代之牙（`ArchaicTooth`）** 里有一张写死的映射表
/// （重击→破击、中和→压制、双重施法→四重施法…），获得该遗物时把牌组里那张起始卡
/// `CardCmd.Transform` 成对应的先古卡，并且**继承原来的升级等级与附魔**。
/// 那张遗物由**欧洛巴斯事件**发放，而事件只在 `SetupForPlayer` 返回 true 时才把选项摆出来
/// —— 也就是说**牌组里得先有一张映射表认识的起始卡**，盗贼才见得到这个选项。
///
/// 我们不用去碰那张私有映射表：**BaseLib 已经内置了扩展点**
/// （`BaseLib.Patches.Content.ArchaicToothTranscendenceUpgradesPatch`）——
/// 卡牌实现 <c>BaseLib.Abstracts.ITranscendenceCard</c> 就会在运行时被自动塞进映射表。
/// 所以 <see cref="WingIt"/> 上挂了那个接口，指向本卡；接线只在这一处，没有 Harmony 补丁。
///
/// ## 与随机应变的三处差异
///   1. 候选池换成**先古**稀有度（<see cref="CardRarity.Ancient"/>）；
///   2. **候选 = 百科里除黑色（盗贼自己那一池）以外的先古卡** —— 过滤 <c>ModelDb.AllCards</c>
///      （`NCardLibraryGrid` 枚举卡牌图鉴用的就是这个集合），所以其他角色池、无色/事件池
///      （神化/幻影/许愿… 那 8 张在 `EventCardPool`）、以及本模组的先古卡**全都在内**；
///      排掉的是**本卡自己**（变成自己等于白费一次效果）与**盗贼自己的池**（= 黑色）。
///      ⚠️ 排自己那一池**今天是个空操作**（盗贼池里除千面外没有别的先古卡），加它只是让代码
///      与卡面文案「**非黑色**的先古卡牌」对齐 —— 用户 2026-10-04 明确"描述改成非黑色，本质不变"。
///      实测池子约 22 张：原版五色各 2 + 事件池 8 + 主模组 4（吟游 2 / 瘟疫 2）。
///   3. 稀有度是 <see cref="CardRarity.Ancient"/>（与破击/压制那 5 张超越卡同级），
///      因此既不会进奖励桶、也不参与战斗内随机生成。
///
/// ⚠️ **候选绝不能走 `CardFactory.GetDistinctForCombat`** —— 它内部的 `FilterForCombat` 会把
/// `CardRarity.Ancient` 整个过滤掉（那是给"战斗内随机造牌"用的，先古卡本就不该被随机造出来），
/// 结果是候选永远是空列表。这里只能自己 `TakeRandom` + `CreateCard`（其他过滤照旧要做）。
///
/// 升级口径与 <see cref="WingIt"/> 一致（用户拍板）：**本卡升级后，候选全部是已升级版本**。
/// 而本卡自己是否升级由古代之牙决定（它继承被超越那张起始卡的升级等级）。
/// </summary>
public sealed class ThousandFaces : ThiefCard
{
    /// <summary>候选张数（与随机应变一致，取本体「发现」类效果的惯例 3 张）。</summary>
    private const int OptionCount = 3;

    /// <summary>本场已经选过（每张牌只弹一次）。见 <see cref="WingIt"/> 的同名字段。</summary>
    private bool _resolved;

    public ThousandFaces()
        : base(1, CardType.Skill, CardRarity.Ancient, TargetType.Self)
    {
    }

    // 千面允许先古稀有度，仍须尊重每张牌自己的战斗生成限制。
    private static bool IsGeneratableAncient(CardModel card) =>
        card.Rarity == CardRarity.Ancient && card.CanBeGeneratedInCombat;

    /// <summary>
    /// 第一回合**抽手牌之前**弹三选一。为什么是这个钩子而不是 `BeforeCombatStart`、
    /// 为什么必须是抽牌堆里的战斗克隆 —— 全部同 <see cref="WingIt"/>，见那张卡的类注释。
    /// </summary>
    /// <summary>卡面提到「非黑色」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.NotBlack)
    ];

    public override async Task BeforeHandDraw(Player player, PlayerChoiceContext choiceContext, ICombatState combatState)
    {
        if (_resolved) return;
        if (Owner is not { } owner) return;
        if (player != owner) return;
        if (owner.PlayerCombatState?.TurnNumber != 1) return;
        if (Pile?.IsCombatPile != true) return;   // ★ 只动战斗克隆，绝不碰牌组原牌

        _resolved = true;

        // ---- 攒候选：**非黑色的先古卡**（卡面文案：`非黑色的先古卡牌`）----
        // `ModelDb.AllCards` 就是卡牌图鉴枚举用的那个集合（见 NCardLibraryGrid），
        // 所以候选天然覆盖其他角色池、无色/事件池、以及本模组的先古卡。
        // 再排掉两样：**本卡自己**（变成自己没有意义）与**黑色牌**（= 盗贼自己的牌）。
        // 后者走的是**统一判据** `CardUsability.IsNonBlack`（2026-10-11 改；原先自写的
        // "卡池 != 盗贼池"看着等价、实则读不到「夜之化身」的改写）—— 于是开了夜之化身时，
        // 盗贼自己的先古卡也进候选，与卡面「非黑色的先古卡牌」的自定义一致。
        // 随机走 RunState.Rng 保证多人确定性；TakeRandom 内部是 UnstableShuffle + Take，
        // 候选不足 3 张也不会炸。
        List<CardModel> candidates = ModelDb.AllCards
            .Where(IsGeneratableAncient)
            .Where(card => card.Id != Id
                           && CardUsability.IsNonBlack(card, owner.Creature))
            .WhereUsable(owner)
            .TakeRandom(OptionCount, owner.RunState.Rng.CombatCardGeneration)
            .Select(card => combatState.CreateCard(card, owner))
            .ToList();

        if (candidates.Count == 0)
        {
            //其他角色都没解锁时会出现。不弹空界面，本场这张牌就当白板。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] 千面找不到候选卡（百科里一张先古卡都没有？），本场不发生任何变化。");
            return;
        }

        // ---- 升级收益：本卡升级后，候选**全部**是已升级版本（与随机应变同一口径）----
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

        //把**这张牌自己**（抽牌堆里的克隆）变成选中的那张；战斗结束战斗牌堆清空 → 自动还原。
        await CardCmd.Transform(this, chosen);
    }
}
