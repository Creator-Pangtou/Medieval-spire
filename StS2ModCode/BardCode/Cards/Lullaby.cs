using MedievalSpire.CardEffects;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 摇篮曲（Lullaby）——3 费技能（罕见）。
/// **乐曲**。**回声**。获得 4 点格挡。这张牌在本回合耗能减少 1（每次打出后，可叠加）。
/// 降调：所有敌人失去 2（3）点力量。
///
/// 「每次打出后 -1」是「桥段」的镜像（桥段是每次 +1），所以同样用
/// <c>EnergyCost.AddThisTurn</c>：回合结束自动清，且**不会**被这次打出立刻擦掉
/// （AddThisTurnOrUntilPlayed 才是那个会被立刻清掉的版本）。
/// 配合「回声」回手，本回合内费用会一路走低：3 → 2 → 1 → 1…
/// 停在 1 是回声自带"耗能不低于 1"的保底（见 Patches.EchoCostFloorPatch）。
/// ⚠️ 那个保底原先按"结果是否为负"放行，导致打到第 4 次时累计 -4、原始费用成 -1、
/// 引擎提前 return，费用直接掉到 0（已修，判据改成看卡牌本身的费用）。
///
/// 三个关键词都是**真拥有**：乐曲（抽到自动打出）、回声（打出后回手）、
/// 降调（自己就带降调效果，会亮蓝环并吃合奏形态的额外触发）。
///
/// 「失去力量」是**本回合**的临时削弱（回合末自动恢复），走
/// <see cref="Powers.LullabyStrengthDown"/>——复刻本体尖啸（PiercingWail）的
/// <c>TemporaryStrengthPower</c> 机制，不是永久扣力量。
/// 注意施加的是**正数**层数，由那个 power 自己按 <c>IsPositive=false</c> 扣成负力量。
/// </summary>
// ⚠️ 类名必须避开本体同名卡（0.113/0.114 本体新增 Models.Cards.Lullaby）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-LULLABY
// （卡图路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
[CustomID("STS2MOD-LULLABY")]
public sealed class BardLullaby : BardCard
{
    /// <summary>降调让敌人本回合失去的力量（设计稿里的 `3（4）`）。</summary>
    private const string StrengthKey = "StrengthLoss";

    /// <summary>每次打出后本回合减多少费。</summary>
    private const int CostDrop = 1;

    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Melody, BardKeywords.Echo, BardKeywords.Downbeat];

    public override bool GainsBlock => true;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new DynamicVar(StrengthKey, 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public BardLullaby()
        : base(3, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState is not { } combatState) return;

        await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);

        decimal loss = DynamicVars[StrengthKey].BaseValue;
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                //施加**正数**层数，由 power 自己按 IsPositive=false 扣成负力量（本体尖啸同款）。
                CombatFlourish.Drowse(enemy);
                await PowerCmd.Apply<LullabyStrengthDown>(choiceContext, enemy, loss, Owner.Creature, this);
            }
        });

        //本回合费用 -1，可叠加。
        EnergyCost.AddThisTurn(-CostDrop);

        //AddThisTurn 只写数据、不发事件，卡面数字得手动刷（与桥段同一套做法）。
        //此刻它可能已经在回手途中，FindOnTable 查得到就刷、查不到就算了。
        NCard.FindOnTable(this)?.PlayRandomizeCostAnim();
    }

    /// <summary>滑弦强制触发：降调 = 所有敌人本回合失去力量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Downbeat) return;
        if (CombatState is not { } combatState) return;

        decimal loss = DynamicVars[StrengthKey].BaseValue;
        foreach (Creature enemy in combatState.HittableEnemies)
        {
            //强制旋律（滑弦）不是"打出"：对敌减益的 cardSource 传 null（见 MagicStone 守藏同款注释）。
            CombatFlourish.Drowse(enemy);
            await PowerCmd.Apply<LullabyStrengthDown>(choiceContext, enemy, loss, Owner.Creature, null);
        }
    }

    /// <summary>升级：降调让敌人本回合失去的力量 3 → 4（费用与格挡不变）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars[StrengthKey].UpgradeValueBy(1m);
    }
}
