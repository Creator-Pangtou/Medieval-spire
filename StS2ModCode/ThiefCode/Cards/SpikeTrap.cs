using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 刺钉（Spike Trap）—— 罕见工具 token：0 费**能力**，获得 2（3）层荆棘。由「一应俱全」放入手牌。
///
/// 荆棘用**本体的 <see cref="ThornsPower"/>**（"被攻击时对攻击者造成等量伤害"），不自己造一份：
/// 模组与本体共用状态是既有做法（活力/临时力量也是直接借本体的）。
///
/// ⚠️ **名字改过**：设计稿原名「铁蒺藜」，与本体静默者的卡牌 `CALTROPS` 中英文全撞
/// （本体中文也叫「铁蒺藜」、英文也叫 "Caltrops"）→ 2026-10-05 用户拍板改叫**刺钉**，
/// 英文 `Spike Trap`，类名 `SpikeTrap`，卡图 `spike_trap.png`。**类名/键名都不要再改回 Caltrops。**
/// </summary>
public sealed class SpikeTrap : ThiefTool
{
    /// <summary>荆棘层数：基础 2，升级 3（设计稿的 `2（3）`）。</summary>
    private const string ThornsKey = "Thorns";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ThornsKey, 2m)
    ];

    /// <summary>荆棘是本体 power 不是关键词，卡面 hover 自己挂。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<ThornsPower>()
    ];

    public SpikeTrap()
        : base(0, CardType.Power, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await PowerCmd.Apply<ThornsPower>(
            choiceContext, Owner.Creature, DynamicVars[ThornsKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：2 → 3（设计稿的 `2（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[ThornsKey].UpgradeValueBy(1m);
    }
}
