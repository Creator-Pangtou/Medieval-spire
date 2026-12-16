using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ThiefCode.Keywords;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 利用（Utilize）—— 稀有技能：2（1）费，
/// **将所有状态牌和诅咒牌变化为随机工具牌，无论它们在哪**
/// （设计稿点名了范围：手牌 / 抽牌堆 / 弃牌堆 / **消耗堆** —— 但不含牌组）。
///
/// ## 它是盗贼对付"脏牌"的解药
/// 本体的状态牌（粘液/伤口这类）与诅咒牌打进牌组后只能靠"消耗/移除"处理；
/// 这张牌把它们**当场变成工具** —— 消耗堆里沉着的那些也能捞回来变成资源
/// （变出来的工具留在消耗堆里，正好给「工具乱舞」数上）。
/// 「不义之财」是"从牌组里永久移除一张"，本牌是"战斗内把一堆垃圾变成工具"，两者互补。
///
/// ## 一次性批量变化（照「豪赌」的写法）
/// 用 `CardTransformation(原牌, 替换牌)` 建一批，一次 `CardCmd.Transform` —— 批量版会把替换牌
/// 放回**各自原本所在的牌堆与索引**（所以抽牌堆里的还在抽牌堆、消耗堆里的还在消耗堆），
/// 只跑一遍统一的特效与钩子链。逐张 Transform 会打乱这个语义。
///
/// ## 三条判据
///  · **状态/诅咒** = `card.Type is CardType.Status or CardType.Curse`；
///  · **可变化** = `card.IsTransformable`（引擎要求；硬塞不可变化的牌进去，批量 Transform 会**抛异常**）；
///  · **随机的工具** = <see cref="ThiefTool.CreateRandomTool"/>（按档次加权、走
///    `RunState.Rng.CombatCardGeneration` 那条流保证多人一致）；每张各掷一次骰。
///
/// ⚠️ 工具是本体 `TokenCardPool` 的 token，`CanBeGeneratedInCombat => false` **不影响**这里 ——
/// `combatState.CreateCard` 是直造，不经过任何随机生成过滤器（见 <see cref="ThiefTool"/> 的注释）。
/// </summary>
public sealed class Utilize : ThiefCard
{
    /// <summary>设计稿点名的四个战斗牌堆（不含牌组 —— 牌组里的是"永久牌"，变它等于改存档）。</summary>
    private static readonly PileType[] TargetPiles =
        [PileType.Hand, PileType.Draw, PileType.Discard, PileType.Exhaust];

    public Utilize()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>卡面提到「工具」→ 挂上术语条目的 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Tool)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner.Creature.CombatState is not { } combatState) return;

        //先快照：四个牌堆里所有"能变化"的状态/诅咒牌（别抱着实时视图边遍历边改集合）。
        List<CardModel> victims = [];
        foreach (PileType pileType in TargetPiles)
        {
            victims.AddRange(pileType.GetPile(Owner).Cards.Where(IsStatusOrCurse));
        }

        if (victims.Count == 0) return;

        //每张各配一件随机工具（掷骰一次/张；造不出来就停下，已经配好的那批照变）。
        List<CardTransformation> transformations = [];
        foreach (CardModel victim in victims)
        {
            if (ThiefTool.CreateRandomTool(Owner, combatState) is not { } tool) break;
            transformations.Add(new CardTransformation(victim, tool));
        }

        if (transformations.Count == 0) return;

        //批量变化：rng 传 null（每张都已带替换牌），不播预览动画（一次变一堆，逐个播太吵）。
        await CardCmd.Transform(transformations, null, CardPreviewStyle.None);
    }

    /// <summary>「该变谁」：状态牌或诅咒牌，且引擎允许变化（不可变化的牌塞进去会让批量 Transform 抛异常）。</summary>
    private static bool IsStatusOrCurse(CardModel card)
        => (card.Type is CardType.Status or CardType.Curse) && card.IsTransformable;

    /// <summary>升级：2 费 → 1 费（设计稿的 `2（1）费`）。效果不变。</summary>
    protected override void OnUpgrade()
    {
        EnergyCost.UpgradeBy(-1);
    }
}
