using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.StS2ModCode.Cards;

/// <summary>
/// 意外发现（Unexpected Finding）——1 费技能，稀有卡。
/// 获得 1 个药水槽位和 1（2）瓶随机药水。
///
/// 一次性机制（参考偷窃草蜢偷牌 + 诅咒愧疚的移出卡组）：
///  - 归位类型返回 None（原版 Dupe/能力卡同款）：打出流程自动 RemoveFromCombat——
///    卡直接消失（不经过弃牌堆），本场不再出现；不依赖"消耗"词条，附魔去除消耗后仍每场一次。
///  - OnPlay 中从 run 级牌组永久移除（照抄 SwipePower.Steal 的 RemoveFromDeck(DeckVersion)）；
///    仅移除"本场已打出"的牌组版本，未打出的战斗结束仍留在牌组。
/// </summary>
public sealed class UnexpectedFinding : StS2Card
{
    public override bool CanBeGeneratedInCombat => false;

    /// <summary>打出后广播（供外部移除器监听——预留；当前由 None 归位直接移除）。</summary>
    public static event Action<UnexpectedFinding>? PlayedSignal;

    private const string _potionsKey = "Potions";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_potionsKey, 1m)
    ];

    public UnexpectedFinding()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>
    /// 打出后归位位置：pileType 为 None → 打出流程自动从战斗移除（原版 Dupe/能力卡同款，
    /// 卡直接消失，不经过弃牌堆）。0.111 起归位 API 从 GetResultPileTypeForCardPlay
    /// 改为返回 (player, pileType, position) 的 CardLocation。
    /// </summary>
    protected override CardLocation GetResultLocationForCardPlay() => new(Owner, PileType.None, CardPilePosition.None);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState?.RunState is not { } runState) return;

        //永久获得 1 个药水槽位。
        Owner.AddToMaxPotionCount(1);

        //获得随机药水入空槽；药水失败（如槽满/生成异常）不影响卡牌本身与移除。
        try
        {
            int potions = (int)DynamicVars[_potionsKey].BaseValue;
            for (int i = 0; i < potions; i++)
            {
                //药水流口径同原版：CombatPotionGeneration（见 BatchBrew 注释）。
                if (!await PotionHelper.GiveRandomPotion(Owner, runState.Rng.CombatPotionGeneration))
                {
                    break;
                }
            }
        }
        catch (Exception e)
        {
            //药水获取不允许异常泄漏（会中断打出流程导致卡牌悬浮）。
            Godot.GD.PushError($"[StS2Mod] 意外发现药水获取异常: {e}");
        }

        //从 run 级牌组永久移除（照抄 SwipePower.Steal；控制台生成等无牌组版本的卡自动跳过）。
        if (DeckVersion is { Pile.Type: PileType.Deck } deckVersion)
        {
            await CardPileCmd.RemoveFromDeck(deckVersion, showPreview: false);
        }

        //信号（预留——供外部移除器；当前 None 归位已处理战斗实例）。
        PlayedSignal?.Invoke(this);
    }

    protected override void OnUpgrade()
    {
        //升级：药水 1→2。
        DynamicVars[_potionsKey].UpgradeValueBy(1m);
    }
}
