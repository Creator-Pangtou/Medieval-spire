using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

using MedievalSpire.CardEffects;

namespace StS2Mod.ThiefCode.Powers;

/// <summary>
/// 通缉令的**赏金标记**（挂在被通缉的敌人身上；**层数 = 待发金币**，两张通缉令 = 双份赏金）。
/// 有人把它打死时，给击杀者挂一张收据 <see cref="BountyPower"/>（层数 = 金币），收据在战斗结束时发钱。
///
/// ## 击杀归属（作者 2026-10-14 拍板：**谁打死谁拿**）
/// "致死那一下"用引擎自带的 <see cref="DamageResult.WasTargetKilled"/> 判 —— 别去猜 HP
/// （伤害管线里 `AfterCurrentHpChanged` 先跑、`AfterDamageGiven` 后跑，且致死时
/// `AfterDamageReceived` 被**刻意跳过**；`WasTargetKilled` 是现成的判据）。
/// 于是：队友抢的人头归队友、中毒/疫病/荆棘这类 DoT 收尾也照样算（dealer 就是施加者）。
///
/// **灾厄（DoomPower）那条路是例外**：它走 `CreatureCmd.Kill` 直接判死、**不产生伤害**，
/// 所以没有任何伤害钩子会响 —— 这时退回认「灾厄的施加者」（`DoomPower.Applier`）。
/// 用 <c>_lethalBlowSeen</c> 把两条路分开：见过致死伤害就只认那一下的经手人
/// （哪怕经手人是敌人 → 不发钱），完全没见过致死伤害才认灾厄。
///
/// ## 这一条是 Debuff，但被登记为「机制型」
/// `Type = Debuff` 是为了让它落在敌人身上时显示成减益，但**层数是金币数、不是层数语义**，
/// 所以要登记进 <c>PowerExtensions.IsMechanicDebuff</c> 的名单，否则「加深」会把赏金翻倍、
/// 「刺入伤口」会把它算成一种减益 —— 那都是错的。
///
/// ⚠️ 字段 <c>_lethalDealer</c> 存的是 Creature 引用，战斗存档/掉线重连**不一定能带过去**
/// （带不过去就是"这条赏金不发了"，不会错发）；这是刻意选的失败方向。
///
/// ⚠️ 图标按 entry 推导：`images/powers/wanted_poster_power.png`（缺失时静默回退占位图）。
/// </summary>
public sealed class WantedPosterPower : ThiefPower
{
    /// <summary>"致死那一下"的经手人；非玩家收尾时为 null（= 不发赏金）。</summary>
    private Creature? _lethalDealer;

    /// <summary>是否见过"致死那一下"的伤害（用于把灾厄那条路区分开）。</summary>
    private bool _lethalBlowSeen;

    public override PowerType Type => PowerType.Debuff;

    /// <summary>Counter：两张通缉令的赏金叠加。</summary>
    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>描述里提到「赏金」→ 挂收据的 hover。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<BountyPower>()
    ];

    /// <summary>记下"打死的这一下"是谁经手的（引擎的 `WasTargetKilled` 是现成判据）。</summary>
    public override Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer, DamageResult result,
        ValueProp props, Creature target, CardModel? cardSource)
    {
        if (target != Owner) return Task.CompletedTask;
        if (!result.WasTargetKilled) return Task.CompletedTask;

        _lethalBlowSeen = true;
        //只认玩家收的尾（敌人之间互相打死不发赏金）。
        _lethalDealer = dealer is { IsPlayer: true } ? dealer : null;
        return Task.CompletedTask;
    }

    /// <summary>真的死了（且不是被"复活类"效果挡下）才发赏金。</summary>
    internal async Task HandleDeathHook(PlayerChoiceContext choiceContext, Creature creature, bool wasRemovalPrevented)
    {
        if (creature != Owner) return;
        if (wasRemovalPrevented) return;

        //有致死伤害 → 认那一下的经手人；完全没见过伤害 → 认灾厄的施加者（灾厄直接判死、不走伤害管线）。
        Creature? killer = _lethalBlowSeen
            ? _lethalDealer
            : Owner.GetPower<DoomPower>()?.Applier;

        if (killer is not { IsPlayer: true }) return;

        //收据挂到击杀者身上（silent：它是隐形的记账 power，不该播"获得状态"的提示）。
        BountyPower? bounty = await PowerCmd.Apply<BountyPower>(
            choiceContext, killer, Amount, Owner, null, silent: true);

        //⚠️ **最后一击会立刻结束战斗，PowerCmd.Apply 在 IsEnding 时直接返回 null**（0.113 引擎
        //   PowerCmd.Apply 开头 `if (CombatManager.Instance.IsEnding) return null`）——
        //   收据挂不上去、战后奖励里就没有这笔钱。玩家报"单体敌人（= 打完就结束）悬赏令不生效"
        //   就是这个原因。这里兜底：apply 没成功且击杀者还活着时，直接把同样的 GoldReward
        //   塞进本场战斗的额外奖励列表（与 BountyPower.AfterCombatEnd 走的是同一个 API/奖励屏）。
        if (bounty is not null)
        {
            CombatFlourish.Bounty(Owner, killer, Amount);
        }
        else if (killer.IsAlive
            && killer.Player is { } player
            && killer.CombatState?.RunState.CurrentRoom is CombatRoom room)
        {
            room.AddExtraReward(player, new GoldReward(Amount, player));
            CombatFlourish.Bounty(Owner, killer, Amount);
        }
    }
}
