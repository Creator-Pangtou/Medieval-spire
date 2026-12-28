using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Cards;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Potions;

/// <summary>
/// 储备药（Stockpile Potion）—— 盗贼专属**罕见**药水。
/// 将 3 张**升级过的随机工具牌**加入手牌。
///
/// ## 逐条照本体狡诈药水（`CunningPotion`，"将 3 张升级过的小刀加入你的手牌"）
/// 反编译两个快照的结论（**这份代码故意取 beta 那一版的口径**）：
///  · 0.107.1：`TargetType.Self`，`OnUse` 里 `Shiv.CreateInHand(base.Owner, n, base.Owner.Creature.CombatState)`；
///  · 0.111.0：**`TargetType.AnyPlayer`**，`AssertValidForTargetedPotion(target)` → 取 `target.Player` 造牌、
///    `CreateInHand(player, n, target.CombatState, base.Owner)`（多出的末参是 creator）。
/// 本药水取 **AnyPlayer**：与本体 0.110+ 的"卡牌类药水可投掷给队友"以及本模组「药袋」「瓶中歌」
/// 的口径一致 —— 单人时不弹选择、直接作用于自己；多人时可选任意角色，**牌进被选中那个人的手牌**。
/// ⚠️ 关键（药袋那条踩过的坑）：`AddGeneratedCardToCombat` 的**牌堆取自 `card.Owner`**，
/// 所以"给谁牌"必须靠**造牌时传 receiver**（<see cref="ThiefTool.CreateRandomToolInHand"/> 的
/// 第一参就是 owner）——只改 <see cref="TargetType"/> 而不改这里，就会投掷给队友、牌却塞进自己手里。
/// 稀有度/使用时机/`{Cards}` 占位符/一条 hover 也都照狡诈药水（`Uncommon` + `CombatOnly` + `CardsVar(3)`）。
///
/// ## 与本模组已有工具效果的差别
/// 走 <see cref="ThiefTool.CreateRandomToolInHand"/>（**按档次加权**随机：普通 4 / 罕见 2 / 稀有 1，
/// 三个档次都可能出）+ `upgraded: true`（进手牌**之前**升级，见该方法的注释）。
/// 检定走 `RunState.Rng.CombatCardGeneration` → 多人 lockstep 两端一致 ✓。
/// 3 张**允许重复**（每次都是新实例）——「应有尽有」「备用工具」同款，与本体一次给 3 张小刀同理。
///
/// ⚠️ 图标：找 `images/potions/stockpile_potion.png`（256×256），**目前没有图** → 回退本体占位图；
/// 出图后两棵树各放一份即可，不用改代码。
/// </summary>
[Pool(typeof(ThiefPotionPool))]
public sealed class StockpilePotion : CustomPotionModel
{
    /// <summary>给几张工具（照狡诈药水写死 3）。</summary>
    private const int ToolCount = 3;

    /// <summary>罕见：进药水奖励池按罕见档掷骰（与狡诈药水同档）。</summary>
    public override PotionRarity Rarity => PotionRarity.Uncommon;

    /// <summary>往手牌塞牌只在战斗中成立（狡诈药水同款）。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军），牌进他的手。理由见类注释。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/stockpile_potion.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "stockpile_potion.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "stockpile_potion_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的 `[blue]{Cards}[/blue]` 取自这里（改张数只动 <see cref="ToolCount"/>）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(ToolCount)
    ];

    /// <summary>
    /// 工具是**随机**的 → 没法像狡诈药水那样 hover 某一张卡，改挂「工具」关键词说明
    /// （与「备用工具」「神奇背包」同款）。注意药水这边是 public override。
    /// </summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        //收牌的人：被投掷的队友（单人时就是自己）。造牌必须用 receiver —— 牌堆取自 card.Owner。
        Player receiver = target!.Player ?? Owner;
        if (receiver.Creature?.CombatState is not { } combatState) return;

        //逐张造 + 入手牌（丢牌的人不在同一端时也各进各的牌堆，与本体"每次一张"的节奏一致）。
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
        {
            await ThiefTool.CreateRandomToolInHand(receiver, combatState, upgraded: true);
        }
    }
}
