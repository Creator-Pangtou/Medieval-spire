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
/// 虐杀（Slaughter）—— 稀有（偏上）能力：1 费，**对生命值低于 50%（75%）的敌人造成的伤害提升 50%**。
///
/// 盗贼的"收割"牌：预谋体系是"攒势 → 一击倾泻"，这张牌让**倾泻的那一下打在残血敌人身上更疼** ——
/// 配合高爆发（暗影打击/潜伏一击/硬币射击）正好用来收人头，也能帮「弱点」把血线先压下去。
///
/// ## 阈值存 power 的层数上，且重复打出"只升不降"
/// ⚠️ 见 <see cref="SlaughterPower"/> 的类注释：power 的 `Amount` 存的是**血量阈值百分比**，
/// 不能让它被 Counter 的重复施加以"相加"方式叠成 50+50=100。这里直接 `PowerCmd.Apply`
/// 传**绝对阈值**，由 power 的 `TryModifyPowerAmountReceived` 把最终层数固定为
/// `max(当前, 本次)`：升级版（75）可以覆盖基础版（50），基础版不能把升级版改回 50，
/// 同值重复打出也不会变大。卡片侧不再自己算差值。
///
/// 伤害加成本体、判定口径（只算自己造成的伤害、严格"低于"、不限攻击来源）全在 power 里。
/// </summary>
public sealed class Slaughter : ThiefCard
{
    /// <summary>血量阈值百分比的键名 —— 与本体「红面具」`RedSkull` 用同一个键名（`HpThreshold`）。</summary>
    private const string ThresholdKey = "HpThreshold";

    public Slaughter()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>阈值：基础 50%，升级 75%（设计稿的 `50%（75%）`）。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(ThresholdKey, 50m)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        decimal threshold = DynamicVars[ThresholdKey].BaseValue;

        // 传绝对阈值；重复施加时由 SlaughterPower.TryModifyPowerAmountReceived 取 max，
        // 所以升级版能覆盖基础版，基础版不会把升级版改回去，同值也不会累加。
        await PowerCmd.Apply<SlaughterPower>(
            choiceContext, Owner.Creature, threshold, Owner.Creature, this);
    }

    /// <summary>升级：阈值 50% → 75%（设计稿的 `50%（75%）`）。加成固定 +50%，不随升级变化。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[ThresholdKey].UpgradeValueBy(25m);
    }
}
