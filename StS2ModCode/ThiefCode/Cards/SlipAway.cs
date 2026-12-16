using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 遁逃（Slip Away）—— 普通技能：获得 **8 点格挡**（不随升级变化），并将 **1（2）张烟雾弹**放入手牌。
///
/// 工具套件的"入口"之一：烟雾弹是 0 费抽牌，配合「变装」「出神入化」这类"非黑色牌"收益
/// 可以白嫖触发。工具是无色牌 → 天然属于**非黑色**（但不属于"其他颜色"）。
///
/// ## 升级口径（2026-10-05 用户改）
/// 旧版是"格挡 7（10） + 固定 2 张烟雾弹"，现改成"**格挡固定 8** + 烟雾弹 1（2）" ——
/// 升级的收益从"更厚的格挡"挪到了"多一张烟雾弹"，所以格挡那半边**不再随升级变化**，
/// 但 loc 里仍要写 `{Block:diff()}`：`:diff()` 不是"升级会变"的标记，而是**显示预览值**
/// （附魔灵巧 / 坚定不移等修正后的值）并按升级差着色的格式化器；固定值在没有修正时不会标绿。
/// 裸 `{Block}` 只显示 BaseValue，会出现"实际打出值变了、卡面不变"（2026-10-22 玩家报）。
///
/// ## 名字改过（英文）
/// 中文「遁逃」不撞本体，但英文**不能**叫 "Escape" —— 本体 pck 里已经有 `ESCAPE.title` = "Escape"
/// （中文是「逃跑」）。按工程既有的"英文撞名就换名、类名与 ID 不动"的口径，英文取 **Slip Away**。
/// </summary>
public sealed class SlipAway : ThiefCard
{
    /// <summary>放进手牌的烟雾弹张数：基础 1，升级 2（设计稿的 `1（2）`）。</summary>
    private const string SmokeBombsKey = "SmokeBombs";

    /// <summary>本牌会产生格挡。</summary>
    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(8m, ValueProp.Move),
        new DynamicVar(SmokeBombsKey, 1m)
    ];

    /// <summary>卡面提到「烟雾弹」→ 挂上那张牌的悬停预览（本体范本：刀刃之舞挂小刀）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromCard<SmokeBomb>()
    ];

    public SlipAway()
        : base(1, CardType.Skill, CardRarity.Common, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        if (Owner.Creature.CombatState is not { } combatState) return;
        await ThiefTool.CreateToolsInHand<SmokeBomb>(Owner, DynamicVars[SmokeBombsKey].IntValue, combatState);
    }

    /// <summary>升级：烟雾弹 1 → 2 张（设计稿的 `1（2）`）。**格挡固定 8，不随升级变化**。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[SmokeBombsKey].UpgradeValueBy(1m);
    }
}
