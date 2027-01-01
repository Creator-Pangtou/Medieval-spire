using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 不义之财（Ill-Gotten Gains）—— 稀有技能：1 费，获得 **100（150）层赃物**，
/// 并**将此牌从本场战斗以及你的卡组中移除**。
///
/// ## 它是"一次性换一大笔金币"的牌
/// 赃物（<see cref="LootPower"/>）在战斗结束时换算成金币，100（150）层远超「窃取」的 4（5）层 ——
/// 代价是这张牌**用一次就永久消失**（从牌组里彻底删掉），所以它是一张"卖掉未来的一张牌换钱"的牌。
///
/// ## 移除的两半（照抄瘟疫医生的「意外发现」UnexpectedFinding，用户指定参照）
///  1. **本场战斗**：归位类型返回 `PileType.None` —— 打出流程会自动把它从战斗里拿掉
///     （本体 Dupe / 能力牌同款路径），卡直接消失、不经过弃牌堆，本场不会再抽到；
///  2. **卡组**：在 `OnPlay` 里对 <c>DeckVersion</c> 调 `CardPileCmd.RemoveFromDeck` ——
///     永久从 run 级牌组删除（照抄本体 `SwipePower.Steal`）。
///     ⚠️ `DeckVersion` 可能为 null（控制台直接生成的战斗卡没有牌组版本），所以**必须判空**。
///
/// ## ⚠️ 归位 API 在 0.111 改了名与形状（`#if BETA` 分叉）
/// 0.107 是 `protected override PileType GetResultPileTypeForCardPlay()`；
/// 0.111 换成 `protected override CardLocation GetResultLocationForCardPlay()`，
/// 返回 `new CardLocation(player, pileType, position)`（成员是**小写**的：`player`/`pileType`/`position`）。
/// 语义两边完全一样，写法照抄吟游 <c>BardCard</c> 的那处分叉。
///
/// ⚠️ 这张牌**不带「消耗」关键词**：设计稿区分了"消耗"（进消耗堆、还能被「翻找」捞回来）
/// 与"移除"（彻底消失）。用消耗来实现就做不出"从卡组里删掉"这半边。
/// </summary>
public sealed class IllGottenGains : ThiefCard
{
    public override bool CanBeGeneratedInCombat => false;

    /// <summary>获得的赃物层数：基础 100，升级 150（设计稿的 `100（150）`）。</summary>
    private const string LootKey = "Loot";

    public IllGottenGains()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(LootKey, 100m)
    ];

    /// <summary>赃物是 power 不是关键词，卡面 hover 自己挂（与窃取/剽窃同款）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<LootPower>()
    ];

#if BETA
    /// <summary>beta（0.111）：归位 API 返回 <c>CardLocation</c>。`None` = 打出后从战斗移除。</summary>
    protected override CardLocation GetResultLocationForCardPlay()
        => new(Owner, PileType.None, CardPilePosition.Bottom);
#else
    /// <summary>0.107：归位 API 只返回 <c>PileType</c>。`None` = 打出后从战斗移除。</summary>
    protected override PileType GetResultPileTypeForCardPlay() => PileType.None;
#endif

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //silent: true —— 赃物是常驻计数器，别播"获得状态"的提示音/特效。
        await PowerCmd.Apply<LootPower>(
            choiceContext, Owner.Creature, DynamicVars[LootKey].BaseValue, Owner.Creature, null, silent: true);

        //从 run 级牌组永久移除（控制台生成等无牌组版本的卡自动跳过）——
        //与「意外发现」同一处时机：OnPlay 末尾、归位之前。
        if (DeckVersion is { Pile.Type: PileType.Deck } deckVersion)
        {
            await CardPileCmd.RemoveFromDeck(deckVersion, showPreview: false);
        }
    }

    /// <summary>升级：赃物 100 → 150（设计稿的 `100（150）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[LootKey].UpgradeValueBy(50m);
    }
}
