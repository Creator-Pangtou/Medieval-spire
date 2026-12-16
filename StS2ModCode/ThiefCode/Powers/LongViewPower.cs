using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.ThiefCode.Utils;
using System.Threading.Tasks;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 目光长远的「每回合开始」那一半：**每到自己回合开始，获得 <see cref="PowerModel.Amount"/> 点预谋**。
///
/// 另一半（上限 +2）由 <see cref="PremeditationSlotsPower"/> 承担 —— 它本来就是为了"战斗内提升上限"
/// 造的载体，`Premeditation.Max` 会自动把它算进去，不用改解析器。所以这张卡会同时挂两个 power：
/// 一个隐藏的槽位载体 + 这个每回合来源。
///
/// 时机用 `AfterPlayerTurnStart`：本体的顺序是**先抽手牌、再跑这个钩子**
/// （见 `CombatManager.SetupPlayerTurn`），所以它是"这个回合真正开始之后"。
/// （想要"抽牌前"就得挂 `BeforeHandDraw`，那种时机对"回合开始获得资源"没有区别，这里按常规写。）
///
/// 获得走 <see cref="Premeditation.GainAsync"/>：钳上限、挂"已揭示"标记都由它负责，
/// 所以满上限时不会溢出，非盗贼角色拿到这张牌时也能正确显示出预谋槽。
/// </summary>
public sealed class LongViewPower : ThiefPower
{
    public override PowerType Type => PowerType.Buff;

    /// <summary>层数 = 每回合开始时获得的预谋值（打出两张就是每回合 +2）。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「预谋」→ 挂上关键词 hover（自定义关键词不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromKeyword(ThiefKeywords.Premeditation)
    ];

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext, Player player)
    {
        //只认自己的回合开始（这个钩子对每个玩家的回合都会广播）。
        if (Owner.Player is not { } owner || player != owner) return;

        await Premeditation.GainAsync(choiceContext, player, Amount);
    }
}
