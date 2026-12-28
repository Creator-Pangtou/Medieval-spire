using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Potions;

/// <summary>
/// 时之沙（Sands of Time）——吟游诗人的**稀有**药水。
/// 使目标获得一层「额外回合」：该玩家本回合结束时立刻再打一个回合。
///
/// 【与谁同源】施加的就是 <see cref="BardExtraTurnPower"/> —— 与先古牌「史诗」的落幕、
/// 遗物「木马模型」**同一个 power**，所以层数语义、可见性（现在带沙漏图标）、
/// 兑现时机完全一致：引擎在**玩家回合结束时**（切到敌方那一侧的时刻）问
/// <c>ShouldTakeExtraTurn</c>，点头才多给一个回合。
/// 推论：若在**敌人回合**里喝，这层 buff 会挂到下一个回合结束才兑现——引擎的固有结算点，非本药水特例。
///
/// 【多人可对友军使用】用 <see cref="TargetType.AnyPlayer"/>（与「瓶中歌」同款）：
/// **单人时不做目标选择、直接用在自己身上；多人时弹目标选择，可选任意角色**，
/// buff 落在**被选中的人**身上（施加者仍记为喝药的人）。
/// 本体所有能对友军用的增益药水（敏捷药水/格挡药水…）都是这个值；
/// <c>AnyAlly</c> 是"排除自己"的友军专用、单人局不出现，不适用。
///
/// 【写法】照本体同值的 <c>DexterityPotion</c>：<c>AssertValidForTargetedPotion(target)</c> 前置校验，
/// 效果施加到 <c>target</c>（而不是 <c>Owner.Creature</c>）。
///
/// 图标约定：<c>images/potions/sands_of_time.png</c>（256×256），缺图时回退原版占位图。
/// </summary>
[Pool(typeof(BardPotionPool))]
public sealed class SandsOfTime : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Rare;

    /// <summary>额外回合只存在于战斗内，所以只在战斗中用。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军）。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/sands_of_time.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "sands_of_time.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "sands_of_time_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>
    /// 收益是「额外回合」，挂它的说明。
    /// 注意药水这边是 <c>public override</c>（<c>PotionModel.ExtraHoverTips</c> 本身即 public）。
    /// </summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BardExtraTurnPower>()
    ];

    /// <summary>
    /// 描述里的 {ExtraTurnPower} 取自这里：层数 = 额外回合数（强效药翻倍 → 2 个额外回合）。
    /// ⚠️ 名字必须**显式**写成 "ExtraTurnPower"：`PowerVar&lt;T&gt;` 默认取 `typeof(T).Name`，
    /// 而能力类为避开本体同名已改叫 <c>BardExtraTurnPower</c> —— 不钉住名字，
    /// potions.json 里的 <c>{ExtraTurnPower}</c> 占位符就找不到变量。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<BardExtraTurnPower>("ExtraTurnPower", 1m)
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        //读 DynamicVars 而不是写死 1m：强效药翻倍的就是这个变量。
        //buff 落在**被选中的目标**身上（友军也行），施加者记为喝药的人。
        //药水没有卡牌来源，最后一个参数传 null。
        await PowerCmd.Apply<BardExtraTurnPower>(choiceContext, target!,
            DynamicVars["ExtraTurnPower"].BaseValue, Owner.Creature, null);
    }
}
