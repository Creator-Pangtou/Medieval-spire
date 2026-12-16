using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.PaladinCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 矢志不渝（Unwavering，内部类名/entry 仍为 EverForward/EVER_FORWARD，只改显示名）——
/// 稀有技能，誓言牌。
///
/// 虽然是「誓言」类型字样，但为了能正常出现在商店与卡牌奖励里，
/// 它是 `CardType.Skill + CardRarity.Rare`（不是 Quest 稀有度）；
/// `IVowCard` 让 <see cref="Patches.VowTypeLabelPatch"/> 仍把类型牌写成「誓言」。
///
/// 效果：这张牌在**手牌**中时，手牌顺序里它左右相邻的卡牌耗能各减少 1。
/// 通过 <see cref="TryModifyEnergyCostInCombat"/> 参与本体的费用计算，所以
/// 卡面费用与商店/奖励展示都会跟着更新。
///
/// 2026-11-11 追加：**一回合内累计失去 10 点生命值**时，从任意牌堆（抽牌/弃牌/消耗……）
/// 把这张牌加入手牌。统计窗口 = 从你的回合开始到下一次你的回合开始（含敌方回合的掉血），
/// 每回合最多触发一次；累计量与触发标记都是战斗克隆上的普通字段，换牌堆不丢，回合开始清零。
/// 与其他"本场战斗"型记账一样挡掉 `PileType.Deck` 本体（run 级钩子也会送到牌组卡）。
/// </summary>
public sealed class EverForward : PaladinCard, IVowCard
{
    /// <summary>
    /// 誓言牌的名字横幅用 Quest 的材质，和「未竟之路」一致；
    /// 稀有度仍是 Rare（为了能正常进商店/卡牌奖励）。
    /// </summary>
    public override string? CustomBannerMaterialPath =>
        "res://materials/cards/banners/card_banner_quest_mat.tres";

    /// <summary>
    /// 卡框贴图也用 Quest 的（未竟之路同款）。本体的 `CardModel.FramePath`
    /// 按 `Type` 选贴图，这里是 Skill 会拿到普通技能框；BaseLib 的
    /// `CustomFrame` 钩子允许单卡覆写，只换外观、不换内部的 Rare 稀有度。
    ///
    /// 为什么**不**直接把 `CardType` 改成 `Quest`：商店的角色卡槽固定是
    /// Attack×2 / Skill×2 / Power×1（`MerchantInventory._coloredCardTypes`），
    /// Quest 类型不会进入任何槽位，会违反“这张牌要能正常出现在商店”的要求。
    /// </summary>
    public override Texture2D? CustomFrame => ResourceLoader.Load<Texture2D>(
        ImageHelper.GetImagePath("atlases/ui_atlas.sprites/card/card_frame_quest_s.tres"),
        null,
        ResourceLoader.CacheMode.Reuse);

    public override int MaxUpgradeLevel => 0;

    public override bool CanBeGeneratedInCombat => false;

    /// <summary>本回合累计失去的生命值（从你上一次回合开始算起）。</summary>
    private decimal _hpLostThisTurn;

    /// <summary>本回合是否已经触发过"回到手牌"。</summary>
    private bool _triggeredThisTurn;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Unplayable, CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new EnergyVar(1)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        base.EnergyHoverTip
    ];

    public EverForward()
        : base(-1, CardType.Skill, CardRarity.Rare, TargetType.None)
    {
    }

    public override bool TryModifyEnergyCostInCombat(
        CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card.Owner != Owner) return false;
        if (Pile?.Type != PileType.Hand) return false;
        if (originalCost < 0m || card.EnergyCost.CostsX) return false;

        List<CardModel> hand = Pile.Cards.ToList();
        int index = hand.IndexOf(this);
        if (index < 0) return false;

        bool adjacent = (index > 0 && hand[index - 1] == card)
                        || (index + 1 < hand.Count && hand[index + 1] == card);
        if (!adjacent) return false;

        decimal reduced = Math.Max(0m, originalCost - 1m);
        if (reduced == originalCost) return false;

        modifiedCost = reduced;
        return true;
    }

    /// <summary>你的回合开始：清零本回合的掉血累计与触发标记（窗口含刚过去的敌方回合）。</summary>
    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (Owner is { } owner && participants.Contains(owner.Creature))
        {
            _hpLostThisTurn = 0m;
            _triggeredThisTurn = false;
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 一回合内累计失去 10 点生命值 → 从任意牌堆（抽牌/弃牌/消耗……）加入手牌，每回合一次。
    /// `AfterCurrentHpChanged` 是 run 级广播，牌组本体也会收到，所以先挡掉 `PileType.Deck`。
    /// </summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        try
        {
            if (Owner is not { } owner || creature != owner.Creature) return;
            if (delta >= 0) return;

            // 只记战斗克隆：run 级钩子也会送到牌组本体（PileType.Deck）。
            if (Pile is not { } pile || pile.Type == PileType.Deck) return;
            if (_triggeredThisTurn) return;

            _hpLostThisTurn += -delta;
            if (_hpLostThisTurn < 10m) return;

            _triggeredThisTurn = true;
            if (pile.Type == PileType.Hand) return;

            await CardPileCmd.Add(this, PileType.Hand);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] EverForward hp-loss handler failed: {e.Message}");
        }
    }
}
