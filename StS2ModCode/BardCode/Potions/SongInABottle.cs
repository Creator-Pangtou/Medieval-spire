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
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Powers;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.BardCode.Potions;

/// <summary>
/// 瓶中歌（Song in a Bottle）——吟游诗人的**普通**药水。
/// 获得 5 层「活力」与 5 层「韵律」（活力加在下一张攻击上、韵律加在下一张能获得格挡的牌上）。
///
/// 【多人可对友军使用】
/// 用 <see cref="TargetType.AnyPlayer"/> —— 本体所有"能对友军用的增益药水"（敏捷药水、
/// 格挡药水、血液药水…）用的都是它，语义正是我们要的：
/// **单人时不做目标选择、直接用在自己身上；多人时弹目标选择，可选任意角色（含友军与自己）**。
/// （另一个值 <c>TargetType.AnyAlly</c> 是**排除自己**的友军专用，单人局根本不会出现，不适用。）
///
/// 施加者记的是**喝药的人**（<c>Owner.Creature</c>），承受者是选中的目标——与本体敏捷药水一致，
/// 所以给友军喝时，那一层活力/韵律落在友军身上、来源算在自己头上。
///
/// 数值走 <c>{VigorPower}</c> / <c>{CadencePower}</c> 占位符（各 5 层，改数值只动 <see cref="Charges"/>）。
/// 结构与本模组的「瓶装疫病」同款（药水池、图标路径、<c>AssertValidForTargetedPotion</c> 前置校验）。
/// 图标约定：<c>images/potions/song_in_a_bottle.png</c>（256×256），缺图时回退原版占位图。
/// </summary>
[Pool(typeof(BardPotionPool))]
public sealed class SongInABottle : CustomPotionModel
{
    /// <summary>给的层数（活力与韵律各这么多）。</summary>
    private const decimal Charges = 5m;

    public override PotionRarity Rarity => PotionRarity.Common;

    /// <summary>活力/韵律都是战斗内状态，所以只在战斗中用。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>单人=自己（不弹选择）；多人=可选任意角色（含友军）。理由见类注释。</summary>
    public override TargetType TargetType => TargetType.AnyPlayer;

    /// <summary>图标：把图放到 images/potions/song_in_a_bottle.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "song_in_a_bottle.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "song_in_a_bottle_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>描述里的两个占位符取自这里。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<VigorPower>(Charges),
        new PowerVar<CadencePower>(Charges)
    ];

    /// <summary>
    /// 两种效果各挂一条 power 说明。
    /// 注意药水这边是 <c>public override</c>（<c>PotionModel.ExtraHoverTips</c> 本身就是 public，
    /// 与卡牌上的 protected 不同——写成 protected 会 CS0507）。
    /// </summary>
    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>(),
        HoverTipFactory.FromPower<CadencePower>()
    ];

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        //两个 Apply 串行 await；施加者 = 喝药的人，承受者 = 选中的目标（含友军）。
        await PowerCmd.Apply<VigorPower>(choiceContext, target!,
            DynamicVars["VigorPower"].BaseValue, Owner.Creature, null);

        await PowerCmd.Apply<CadencePower>(choiceContext, target!,
            DynamicVars["CadencePower"].BaseValue, Owner.Creature, null);
    }
}
