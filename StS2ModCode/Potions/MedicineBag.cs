using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.StS2ModCode.Cards;
using StS2Mod.StS2ModCode.Character;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Potions;

/// <summary>
/// 药袋（Medicine Bag）——罕见品质瘟疫医生专属药水。
/// 将 2 张伤药加入手牌（对标原版亡灵契约师药水尸鬼瓮 PotOfGhouls）。
///
/// 【目标口径（2026-10-04 作者裁定，取代 10-03 的 Self 决定）】**多人可对友军使用**
/// （<c>TargetType.AnyPlayer</c>）——与本体 0.110+ 的「攻击药水 / 技能药水 / 能力药水 / 无色药水」
/// 同一口径：单人时不做目标选择、直接作用于自己；多人时可选任意角色（含自己），
/// **牌进被选中那个人的手牌**。
/// ⚠️ 关键：`AddGeneratedCardsToCombat` 的牌堆取自 `card.Owner`（第三参只是战斗记录的 creator），
/// 所以"给谁牌"必须靠 `CreateCard&lt;Remedy&gt;(receiver)` 的 owner 决定 —— 只改 TargetType
/// 而不改这里，就会重演 10-03 前的老 bug（投掷给队友、牌却塞进自己手里）。
///
/// 类名原为 MedicalKit，与遗物 MedicalKit（医疗包）**同名**——引擎会警告
/// "Two AbstractModels ... share an ID! This might break multiplayer."（按类名判定）。
/// 现改名 MedicineBag，并用 [CustomID] 把模型 id 钉回 STS2MOD-MEDICAL_KIT：
/// 存档引用与本地化键（localization/*/potions.json 里的 STS2MOD-MEDICAL_KIT.*）都不受影响。
/// </summary>
[Pool(typeof(PlagueDoctorPotionPool))]
[CustomID("STS2MOD-MEDICAL_KIT")]
public sealed class MedicineBag : CustomPotionModel
{
    public override PotionRarity Rarity => PotionRarity.Uncommon;
    public override PotionUsage Usage => PotionUsage.CombatOnly;
    // AnyPlayer：单人=不弹选择直接对自己；多人=可选任意角色（含友军与自己），
    // 与本体 0.110+ 攻击/能力药水同一口径（2026-10-04 作者裁定）。
    public override TargetType TargetType => TargetType.AnyPlayer;

    // 图标：后续把图放到 StS2Mod/images/potions/medical_kit.png 即自动生效（未放时回退原版占位图）。
    public override string? CustomPackedImagePath => "medical_kit.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "medical_kit_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2)
    ];

    public override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<Remedy>()
    ];

    /// <summary>
    /// 多人可对友军使用（<see cref="TargetType.AnyPlayer"/>，同本体攻击/能力药水 0.110+ 口径）：
    /// 单人时 target 即自己（引擎在 <c>EnqueueManualUse</c> 里把 null 补成 Owner.Creature），
    /// 多人时 target 是被投掷的队友 —— **牌进他的手**。
    /// 写法照本模组的「瓶中歌 / 纯净之水」：前置 <c>AssertValidForTargetedPotion</c>。
    /// </summary>
    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        PotionModel.AssertValidForTargetedPotion(target);

        //对标 PotOfGhouls：逐张 CreateCard + 批量 AddGeneratedCardsToCombat 入手牌。
        if (Owner.Creature.CombatState is not { } combatState) return;

        //收牌的人：被投掷的队友（单人时就是自己）。牌堆取自 card.Owner —— 所以 CreateCard 必须用 receiver。
        //（第三参 creator 记"喝药的人"，只进战斗记录，与本体 0.111 的攻击药水同款。）
        Player receiver = target!.Player ?? Owner;
        List<CardModel> remedies = [];
        for (int i = 0; i < DynamicVars.Cards.IntValue; i++)
            remedies.Add(combatState.CreateCard<Remedy>(receiver));
        await CardPileCmd.AddGeneratedCardsToCombat(remedies, PileType.Hand, Owner);
    }
}
