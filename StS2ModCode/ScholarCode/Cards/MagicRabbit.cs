using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.ScholarCode.Keywords;

using StS2Mod.StS2ModCode;
namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 魔法兔子（Magic Rabbit）——稀有技能：1（0）费，**保留**、**消耗**。
/// 打出时随机升级 1 张手牌。
/// **守藏**：将一张魔法兔子加入手牌，并在下个回合获得 1 点能量。
/// 升级只降费（1 → 0）；保留/消耗为卡面固有（2026-12-05 作者定稿）。
///
/// · 随机升级走 `Rng.CombatCardSelection`（与进步/擦亮同一条流，多人一致）；
/// · 下回合能量走本体 <see cref="EnergyNextTurnPower"/>（AfterEnergyReset 时发放，可叠加）；
/// · 守藏加入的是**一张全新的基础魔法兔子**（`CombatState.CreateCard`，不带来源牌的升级/附魔），
///   不是本牌的克隆（2026-12-05 作者口径）；`AddGeneratedCardToCombat` 进手牌
///   （登记 `CardGenerated` 历史）；引擎这条命令**只负责塞牌堆、不出视觉**，
///   所以要补 `PreviewCardPileAdd` 飞牌动画并等它落地（照幻象分身的成对约定）；
/// · 守藏跑在 `BeforeFlush`，整段包 try/catch——钩子里任何异常都不能杀掉回合结算；
/// · 新牌自带保留，所以回合末新到手的魔法兔子不会被当回合弃掉。
/// </summary>
public sealed class MagicRabbit : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust, ScholarKeywords.Hoard];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Hoard),
            //描述里点名了「魔法兔子」自己：标金的名字必须有 hover（项目文案规则）。
            //文案写的是基础卡名，升级后 hover 也贴基础牌（2026-12-05 作者口径）。
            HoverTipFactory.FromCard<MagicRabbit>()
        ]);

    public MagicRabbit()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>打出：随机升级 1 张手牌（没有可升级的手牌则跳过）。</summary>
    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return Task.CompletedTask;

        List<CardModel> candidates = PileType.Hand.GetPile(owner).Cards
            .Where(c => c.IsUpgradable)
            .ToList();
        if (candidates.Count == 0) return Task.CompletedTask;

        CardModel? card = owner.RunState.Rng.CombatCardSelection.NextItem(candidates);
        if (card is not null)
            CardCmd.Upgrade(card);

        return Task.CompletedTask;
    }

    /// <summary>升级只降费：1 → 0。</summary>
    protected override void OnUpgrade()
        => EnergyCost.UpgradeBy(-1);

    /// <summary>守藏：下回合 +1 能量，并把一张新的基础魔法兔子加入手牌。</summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner) return;

        try
        {
            await PowerCmd.Apply<EnergyNextTurnPower>(
                choiceContext, owner.Creature, 1m, owner.Creature, this);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 魔法兔子守藏：下回合能量发放失败（继续塞新牌）: {e}");
        }

        try
        {
            if (CombatState is not { } combat) return;

            // 新牌：走 CombatState.CreateCard 而不是 CreateClone —— 升级版打出后加入的
            // 仍是基础「魔法兔子」（1 费），不是魔法兔子+ 的克隆（2026-12-05 作者口径）。
            CardModel rabbit = combat.CreateCard<MagicRabbit>(owner);
            MedievalSpire.CardEffects.RabbitHoard.Entry.Generated(this, rabbit);
            CardPileAddResult added = await CardPileCmd.AddGeneratedCardToCombat(
                rabbit, PileType.Hand, owner, CardPilePosition.Bottom);

            // 飞牌动画照本工程 CardPileFx 的成对约定（同幻象分身）：补预览并等落地。
            CardCmd.PreviewCardPileAdd(added, 0.6f);
            await Cmd.Wait(0.8f);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 魔法兔子守藏：新牌入手失败: {e}");
        }
    }
}
