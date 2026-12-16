using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 渐强（Crescendo）——1 费攻击（稀有）。
/// 造成 2（3）点伤害。获得等同于**未被格挡伤害**的活力（不算被格挡的，也不算过量击杀）。
///
/// 定位是自我增幅：打出的活力加在下一击上，一击比一击响——名字取的就是音乐里的渐强记号。
/// 带「回声」让它打完回手：本体的伤害只是"抽水机"，真正涨起来的是每轮循环叠的活力
/// （费用保底 ≥1 由 <see cref="BardCard"/> 统一处理，见那里的说明）。
/// （2026-09-25 一度去掉过回声并把伤害调到 4（6）；同日又改回来：回声恢复、伤害压下 2（3）。）
///
/// 【"未被格挡伤害"取哪个数】**设计上确认过：实际伤害，不算过量击杀**，
/// 也就是 <c>DamageResult.UnblockedDamage</c> 本身（它就是"敌人实际掉的血"）：
///  · 被格挡掉的部分不算（敌人格挡高时收益明显变低）；
///  · 打完敌人之后多出来的那截（<c>OverkillDamage</c>）**本来就不在 UnblockedDamage 里**，
///    所以不用再减——砍一个 3 血敌人就是 3 点活力。
/// 这个取法让"打残血小怪刷活力"失去意义，也避免一刀砍死时凭空堆出一大叠活力。
///
/// 参考原版无色卡「拳斗」（<c>Fisticuffs</c>，同为 1 费罕见攻击）：写法一样是遍历
/// <c>AttackCommand.Results</c> 求和。**但口径不同**——它取
/// <c>TotalDamage + OverkillDamage</c>（含被格挡的、含过量的"全额伤害"），
/// 本牌取的是实际掉血，被格挡时收益低很多。
///
/// 用攻击结果求和而不是读 `DynamicVars.Damage`——
/// 后者是**基础伤害**，不含力量/活力加成，也完全不知道敌人到底掉了多少血。
/// </summary>
public sealed class Crescendo : BardCard
{
    /// <summary>回声：打出后回手，而不是进弃牌堆（升级不再改变词条，所以常驻声明）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Echo];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(2m, ValueProp.Move)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<VigorPower>()
    ];

    public Crescendo()
        : base(1, CardType.Attack, CardRarity.Rare, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;
        if (cardPlay.Target is not { } target) return;

        AttackCommand attack = await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target)
            .WithHitFx("vfx/vfx_attack_slash")
            .Execute(choiceContext);

        //⚠️ 只取 UnblockedDamage，**不要**再减 OverkillDamage。
        //本体的记账：UnblockedDamage = 敌人实际掉的血（已经不含过量），
        //OverkillDamage 是超出死亡线的那一截、**另外单独记**（见 Creature.cs 赋值处）。
        //所以"实际伤害、不算过量"就是 UnblockedDamage 本身；再减一次会算成负数。
        int dealt = attack.Results
            .SelectMany(results => results)
            .Sum(result => result.UnblockedDamage);

        if (dealt <= 0) return;

        await PowerCmd.Apply<VigorPower>(choiceContext, owner.Creature, dealt, owner.Creature, this);
    }

    /// <summary>升级：伤害 2 → 3（+1；活力按实际伤害算，会跟着一起涨）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(1m);
    }
}
