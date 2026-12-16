using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 烟雾弹（Smoke Bomb）—— 普通工具 token：0 费技能，抽 1 张牌，**升级后再加"预谋 1"**。消耗。
/// 由「遁逃」塞进手牌（2 张）。
///
/// ## 括号 = 升级后才获得（设计稿的 `（预谋1）`）
/// 卡面文案是「抽1张牌。（预谋1）。消耗。」—— 按工程既定的括号口径（见 <c>cards_thief.md</c>），
/// **括号里的内容是升级后才有的**，所以基础版只有"抽 1 张"，升级版多一句"预谋 1"。
/// 这与「目光长远」的 `（固有）`、`（充分准备）` 的 `（保留）` 是同一条规矩。
///
/// 加预谋必须走 <see cref="Premeditation.GainAsync"/>（它负责钳上限、写"已揭示"标记），
/// 不能自己动 power —— 那是 `ThiefCardBase.AfterCardPlayed` 里"预谋牌标记"的判据来源。
/// 本卡**没有**挂 `ThiefKeywords.Premeditation` 关键词（它只是"获得预谋值"，不是预谋牌），
/// 所以那句标记不会由基类补上；但它的 `OnPlay` 走的是同一个入口，规则上并不缺。
/// </summary>
public sealed class SmokeBomb : ThiefTool
{
    /// <summary>抽牌数（固定 1，不随升级变化）。</summary>
    private const decimal DrawCount = 1m;

    /// <summary>升级后额外获得的预谋值（设计稿的 `（预谋1）`）。</summary>
    private const int UpgradedPremeditation = 1;

    /// <summary>消耗（设计稿）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [.. base.CanonicalKeywords, CardKeyword.Exhaust];

    /// <summary>升级版卡面会多出「预谋1」→ 挂上「预谋」关键词的 hover（它不是预谋牌，没有自动 hover）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [PremeditationTip];

    public SmokeBomb()
        : base(0, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CardPileCmd.Draw(choiceContext, DrawCount, Owner);

        //升级收益：+1 预谋（基础版没有这一句）。
        if (IsUpgraded)
        {
            await Premeditation.GainAsync(choiceContext, Owner, UpgradedPremeditation);
        }
    }
}
