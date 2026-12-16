using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 以大欺小（Punch Down）—— 罕见攻击：1 费，造成 9（12）点伤害；
/// **对「爪牙」造成 4 倍伤害**（设计稿：`这张牌对爪牙造成4倍伤害`）。
///
/// ## 「爪牙」用引擎自己的判据，不自己写名单
/// 本体给爪牙挂的是 <see cref="MinionPower"/>（它的词条就叫「爪牙」，描述是"爪牙会在他们的领导者死亡时
/// 放弃战斗"）。引擎把"带这类 power 的敌人"统一叫作 **secondary enemy**
/// （`Creature.IsSecondaryEnemy`：遍历身上的 power 看 `OwnerIsSecondaryEnemy`；爪牙与幻影都算），
/// 对应的 `IsPrimaryEnemy` 是"能独自活着的那只"。用引擎判据的好处是**将来新增会召唤爪牙的怪物自动生效**，
/// 不必回来补名单 —— 与「奥斯提/奇辉星」那几条机制判据同一个路子。
///
/// ## 倍率必须走钩子，卡面才会跟着变
/// 设计稿专门注了一句「这张牌指向爪牙时，卡面伤害预览要正确」。卡面那个数字走的就是
/// <c>DamageVar.UpdateCardPreview → Hook.ModifyDamage(..., target, ...)</c> —— 也就是**同一条钩子**，
/// 只不过预览时 `cardPlay` 为 null、`cardSource` 就是这张牌、`target` 是当前指向的敌人。
/// 所以倍率写在 <see cref="ModifyDamageMultiplicative"/> 里（不在 `OnPlay` 里手动乘）——
/// 与本体易伤 `VulnerablePower` 是同一个机制：**指向已经挂着易伤的敌人时，卡面数字也会变大**。
///
/// ⚠️ 倍率挂在卡上时**必须靠 `cardSource != this` 早退**：倍率钩子对每个监听者各乘一次，
/// 而牌堆里**每一张牌**都是监听者 —— 不收窄的话，牌组里 N 张同名牌就是 4^N。
/// 这里只认"这一张牌自己打出的那一下"，其余监听者一律返回 1m。
///
/// 预谋的倍率（×(1+0.25×预谋值)）是另一条通道，两者相乘：`9 × 4 × 预谋倍率 × 易伤`。
/// </summary>
public sealed class PunchDown : ThiefCard
{
    /// <summary>对爪牙的伤害倍率（设计稿的「4 倍」）。</summary>
    private const decimal MinionMultiplier = 4m;

    public PunchDown()
        : base(1, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(9m, ValueProp.Move)
    ];

    /// <summary>卡面提到「爪牙」→ 挂本体 <see cref="MinionPower"/> 的词条（说明哪一类敌人算爪牙）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<MinionPower>()
    ];

    // ⚠️ 两个游戏版本的钩子签名不同（0.111 多第 6 参 CardPlay?）——判断逻辑完全一样，
    //    只在签名处分叉、共用下面那个逻辑体（与 PremeditationPower / 吟游 SforzandoPower 同一写法）。
#if BETA
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => MultiplierFor(target, props, cardSource);
#else
    public override decimal ModifyDamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource)
        => MultiplierFor(target, props, cardSource);
#endif

    /// <summary>
    /// 倍率本体（两版本共用）：**只有这张牌自己打向爪牙的那一下** ×4，其余一律 ×1。
    ///
    /// 判据不看 `cardPlay` —— 预览路径（牌还在手里）没有 cardPlay，但它同样要显示 ×4 后的数字，
    /// 这正是设计稿点名要求的那条。返回 1m（不是 0m）表示"不改变伤害"。
    /// </summary>
    private decimal MultiplierFor(Creature? target, ValueProp props, CardModel? cardSource)
    {
        if (cardSource != this) return 1m;

        //只认"攻击伤害"（判据照抄本体 VulnerablePower）——本牌只有这一段伤害，写了更保险。
        if (!props.IsPoweredAttack()) return 1m;

        if (target is not { } victim || !victim.IsSecondaryEnemy) return 1m;

        return MinionMultiplier;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(target).Execute(choiceContext);
    }

    /// <summary>升级：伤害 9 → 12（设计稿的 `9（12）`）。倍率固定 4 倍、不随升级变化。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3m);
    }
}
