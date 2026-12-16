using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Patches;
using StS2Mod.ScholarCode.Utils;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 门道（Knack）：**回合结束时，升级 1 张手牌并在本回合将其保留**。层数可叠加
/// （N 层 = 回合结束选 N 张）。
///
/// 时机用 <see cref="BeforeSideTurnEnd"/>（= Hook.BeforeTurnEnd）：在弃牌之前，
/// 所以这里打的单回合保留能让牌活过本次 flush。玩家**自选**（`CardSelectCmd.FromHand`，
/// 自动钩子里的交互先例见本体 GamblingChip）；
/// 已升级/已满级的牌也能选——只是不升级、照常给保留（文档口径）。
/// **虚无牌不进候选**：它们在 `DoTurnEnd` 阶段（早于 flush）必定消耗，给保留没有意义。
///
/// **升级预览（2026-11-25）**：单选时把这次 `FromHand` 选择切到
/// `NPlayerHand.Mode.UpgradeSelect`（`UpgradePreviewSelection` 开关 + 补丁），
/// 于是普通可升级的牌在选中时显示升级后卡面；已满级的牌靠 `UpgradeInternalGuardPatch`
/// 让预览保持"升级前后一致"（没有绿字）。
/// ⚠️ 叠层（一次选 N 张）时该模式只支持单选，因此退回普通选择（无预览）。
/// </summary>
public sealed class KnackPower : ScholarPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override async Task BeforeSideTurnEnd(
        PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != CombatSide.Player) return;
        if (Owner.IsDead) return;
        if (!participants.Contains(Owner)) return;
        if (Owner.Player is not { } player) return;
        if (Amount <= 0) return;

        List<CardModel> hand = PileType.Hand.GetPile(player).Cards
            .Where(c => !c.Keywords.Contains(CardKeyword.Ethereal))
            .ToList();
        if (hand.Count == 0) return;

        Flash();
        int maxSelect = System.Math.Min(Amount, hand.Count);

        // 单选时打开升级预览（UpgradeSelect 模式）；叠层多选时该模式只支持单选，退回普通模式。
        bool useUpgradePreview = maxSelect == 1;
        UpgradePreviewSelection.Active = useUpgradePreview;

        IEnumerable<CardModel> chosen;
        try
        {
            // ⚠️ source 必须传 null（同书签）：本 power 的选择发生在 `BeforeSideTurnEnd`，
            // 而该钩子的派发器**不会**对监听模型调用 `InvokeExecutionFinished()`。
            // 传 `this` 的话，NPlayerHand 会把「把选中的牌还回手牌」订阅到
            // power.ExecutionFinished 上，而那个事件永远不会触发 → 选中的牌卡在
            // 选牌区/升级预览里（飘在屏幕中间、不能使用），但模型仍在手牌里，
            // 守藏等钩子照常触发（2026-12-06 玩家日志：全知形态飘在屏幕中间）。
            // 传 null 让引擎在选牌结束时**立即**把牌还回手牌。
            chosen = await CardSelectCmd.FromHand(
                choiceContext,
                player,
                new CardSelectorPrefs(SelectionScreenPrompt, 0, maxSelect),
                filter: c => !c.Keywords.Contains(CardKeyword.Ethereal),
                source: null!);
        }
        finally
        {
            UpgradePreviewSelection.Active = false;
        }

        foreach (CardModel card in chosen)
        {
            // 普通牌升级一次即满级；魔法匕首这类"可多次升级"的牌每选一次升一级（作者 2026-11-30 确认）。
            if (card.IsUpgradable)
            {
                CardCmd.Upgrade(card);
            }

            card.GiveSingleTurnRetain();
        }

        // 兜底：选牌收尾异常时把丢失的手牌节点补回来（同书签）。
        HandSelectionSafety.RestoreMissingHandNodes(player, chosen);
    }
}
