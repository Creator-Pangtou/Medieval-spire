using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 木马模型（Trojan Horse Model）——吟游诗人的稀有遗物。
/// **每场战斗一次**：一场战斗中**累计**失去 20 点生命值后，获得「额外回合」。
/// 顶栏有**计数徽标**随时显示"本场已累计失去多少生命值"（写法照本模组「注射器」）；
/// 一旦够 20：计数**归零** → 发一层「额外回合」 → 本遗物**本场战斗失效**（图标置灰、不再计数）。
///
/// （命名：是**特洛伊木马**那个木马，不是摇木马摆件。类名/图标名/本地化键都跟着走
/// `TrojanHorse` / `trojan_horse` / `STS2MOD-TROJAN_HORSE`。）
///
/// 【给的正是「史诗」那层 buff】施加 <see cref="BardExtraTurnPower"/> —— 与先古牌「史诗」的落幕效果
/// **同一个 power**（史诗是 <c>PowerCmd.Apply&lt;BardExtraTurnPower&gt;</c>），所以层数语义、隐藏方式、
/// 兑现时机三者与史诗完全一致：引擎在**玩家回合结束时**（切到敌方那一侧的时刻）逐玩家问
/// `ShouldTakeExtraTurn`，点头才多给一个回合，回合走完再回来递减。
/// 推论：若失血发生在**敌人回合**里，这层 buff 会一直挂到**你下一个回合结束**才兑现（多打一个回合）——
/// 这是引擎额外回合机制的固有结算点，不是本遗物的偏差。
/// 意象上也正好：挨了打，木马肚子里的东西才放出来。
///
/// 【计数口径】`delta < 0` 才算"失去生命值"：引擎在伤害路径广播的是
/// `-实际未格挡伤害`（不是面板伤害，已反编译核实），所以被格挡掉的部分不算 ✓、
/// 过量击杀也不会多算 ✓；回血是正数，直接忽略。自伤/失去生命值类效果走同一条路径，同样计入。
///
/// 【累计口径】2026-09-26 起为**整场战斗累计**：不再按回合清零，一场战斗里一共掉够 20 点就触发
/// （自伤、被小怪磨、被大招打，全都往同一个计数里加）。触发后计数归零、并把
/// <c>Status</c> 置为 <c>RelicStatus.Disabled</c>（图标置灰）—— 这个"失效"状态本身就是
/// "每场战斗一次"的开关：<see cref="AfterCurrentHpChanged"/> 开头见到它就整个短路，
/// 于是本场战斗里既不再计数、也不再触发。
///
/// 【计数徽标】<see cref="ShowCounter"/> + <see cref="DisplayAmount"/> 由引擎在顶栏渲染，
/// 但**引擎不会自己发现数值变了**——每次改动都要调 <c>InvokeDisplayAmountChanged()</c>
/// （照「注射器」Syringe 的写法），否则徽标会停在上一次的值上。
///
/// 计数器是普通字段（战内的临时状态 + 失效开关，都不需要存档；与口罩、手鼓同一处理），
/// 战斗开始时重置。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class TrojanHorse : BardRelic
{
    /// <summary>触发阈值：本场战斗累计失去这么多生命值。</summary>
    private const decimal HpLossThreshold = 20m;

    /// <summary>本场战斗累计失去的生命值（正数）。顶栏徽标显示的就是它。</summary>
    private decimal _hpLostThisCombat;

    /// <summary>本场战斗是否已经触发过（触发后本场失效）。</summary>
    private bool _grantedThisCombat;

    /// <summary>顶栏显示计数徽标（写法照本模组「注射器」：ShowCounter + DisplayAmount + 变更后通知）。</summary>
    public override bool ShowCounter => true;

    /// <summary>徽标数值 = 本场战斗已累计失去的生命值。</summary>
    public override int DisplayAmount => (int)_hpLostThisCombat;

    /// <summary>描述里的 {HpLoss} 取自这里（阈值只写一处）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("HpLoss", HpLossThreshold)
    ];

    /// <summary>收益是「额外回合」，挂它的说明（power 有词条，虽无图标）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BardExtraTurnPower>()
    ];

    /// <summary>稀有：进战利品池按 17% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>每场战斗重置：计数归零、解除失效、徽标归位。</summary>
    public override Task BeforeCombatStart()
    {
        _hpLostThisCombat = 0m;
        _grantedThisCombat = false;
        Status = RelicStatus.Normal;
        InvokeDisplayAmountChanged();
        return Task.CompletedTask;
    }

    /// <summary>自己掉血时累计；本场战斗累计到阈值 → 计数归零 + 发一层「额外回合」+ 本场失效。</summary>
    public override async Task AfterCurrentHpChanged(Creature creature, decimal delta)
    {
        if (_grantedThisCombat) return;
        if (creature != Owner.Creature) return;
        if (delta >= 0m) return;   //正数 = 回血，不算"失去生命值"

        _hpLostThisCombat -= delta;  //delta 为负，取绝对值累加
        InvokeDisplayAmountChanged();   //徽标每次掉血都要跟着涨（引擎只认这个事件）

        if (_hpLostThisCombat < HpLossThreshold) return;

        //够了：计数归零、本场失效（图标置灰），再发一层额外回合。
        _grantedThisCombat = true;
        _hpLostThisCombat = 0m;
        InvokeDisplayAmountChanged();

        Flash();
        Status = RelicStatus.Disabled;   //本场战斗失效（归零后不再计数、不再触发）

        //遗物没有卡牌来源，最后一个参数传 null；层数 1 = 多打一个回合（与史诗的落幕一致）。
        await PowerCmd.Apply<BardExtraTurnPower>(new ThrowingPlayerChoiceContext(), Owner.Creature,
            1m, Owner.Creature, null);
    }
}
