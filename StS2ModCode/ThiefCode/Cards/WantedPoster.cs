using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ThiefCode.Powers;

using MedievalSpire.CardEffects;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 通缉令（Wanted Poster）—— 1 费罕见技能，**多人模式专属**。
/// 给予目标 2 层[弱点]；**击杀这个敌人的玩家**在战斗结束后额外获得 30（40）金币。消耗。
///
/// ## 赏金怎么记账
/// 打出时在敌人身上挂 <see cref="WantedPosterPower"/>（**层数 = 金币数**，两张通缉令就是双份赏金），
/// 由它认领击杀者并给击杀者挂一张收据 <see cref="BountyPower"/>（层数 = 待发金币），
/// 收据在 `AfterCombatEnd` 走 `room.AddExtraReward(...)` 发钱 —— 形制照本体的
/// `RoyaltiesPower`（"战斗结束后获得 Amount 金币"，同一对 API）。
///
/// 击杀归属**不是**"打出通缉令的人"，而是**最后把它打死的人**（作者 2026-10-14 拍板）：
/// 队友抢的人头就归队友。细节见 <see cref="WantedPosterPower"/> 的注释。
///
/// ## 弱点不涉及多人缩放
/// `WeakpointPower` 没有开 `ShouldScaleInMultiplayer`（只有再生/护甲那类"敌人自挂"的状态才开），
/// 所以这里照常 `PowerCmd.Apply` —— 敌人拿到的就是卡面的 2 层。
///
/// ⚠️ 卡图按 entry 推导：`images/card_portraits/wanted_poster.png` + `big/`。
/// </summary>
public sealed class WantedPoster : ThiefCard
{
    private const string _goldKey = "Gold";
    private const string _weakpointKey = "WeakpointPower";

    /// <summary>多人模式专属卡。</summary>
    public override CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.MultiplayerOnly;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new GoldVar(30),
        new PowerVar<WeakpointPower>(2m)
    ];

    /// <summary>描述里提到「弱点」→ 挂 power hover（power 不会自动挂）。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakpointPower>()
    ];

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Exhaust];

    public WantedPoster()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.AnyEnemy)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target) return;

        await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);

        //① 弱点（不衰减的加算型减益，见 WeakpointPower）。
        await CombatFlourish.Cast(Motif.Wanted, Owner.Creature, target);
        await PowerCmd.Apply<WeakpointPower>(choiceContext, target,
            DynamicVars[_weakpointKey].BaseValue, Owner.Creature, this);

        //② 赏金标记（层数 = 金币）。silent 不传：这个标记要看得见（敌人身上挂"通缉令"）。
        await PowerCmd.Apply<WantedPosterPower>(choiceContext, target,
            DynamicVars[_goldKey].BaseValue, Owner.Creature, this);
    }

    protected override void OnUpgrade()
    {
        //升级：赏金 30→40（弱点层数不变）。
        DynamicVars[_goldKey].UpgradeValueBy(10m);
    }
}
