using MedievalSpire.CardEffects;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.ScholarCode.Keywords;

using StS2Mod.StS2ModCode;
using StS2Mod.StS2ModCode.Compat;
namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 幻象分身（Phantom Double）——稀有技能：1 费，**保留 + 消耗**。
/// **抽 1 张牌。守藏：对所有敌人造成 7（9）点伤害，在抽牌堆中加入一张此牌的复制。**
///
/// · 打出只有抽牌；伤害与加复制都在守藏（被保留时）触发；
/// · 伤害用 `ValueProp.Unpowered`（这是技能牌，不吃力量、不算攻击伤害、
///   不触发荆棘/人体蜂巢）；
/// · 「复制」用 `CardModel.CreateClone()`（照殒命暗影口径：保留升级状态/关键词/挂件），
///   用 `CardPilePosition.Random` 插进抽牌堆（随机位置 = 加入）；
/// · 复制出来的那张也会保留 + 守藏，可以继续滚雪球（设计稿如此）。
/// </summary>
public sealed class PhantomDouble : ScholarCard
{
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [CardKeyword.Retain, CardKeyword.Exhaust, ScholarKeywords.Hoard];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(7m, ValueProp.Unpowered)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat([HoverTipFactory.FromKeyword(ScholarKeywords.Hoard)]);

    public PhantomDouble()
        : base(1, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await CardPileCmd.Draw(choiceContext, 1, owner);
    }

    protected override void OnUpgrade()
        => DynamicVars.Damage.UpgradeValueBy(2m);

    /// <summary>
    /// 守藏：全体伤害 + 把一张自己的复制洗入抽牌堆。
    ///
    /// 复制入堆走本体的"生成牌"路径
    /// （`CardModel.CreateClone()` + `CardPileCmd.AddGeneratedCardToCombat`）——
    /// 这是本体所有"往牌堆塞复制/状态牌"的统一写法（「愤怒」、人体蜂巢塞晕眩、幻影之刃塞小刀……），
    /// 会登记战斗历史（`CardGenerated`）并走正常的入场钩子。
    ///
    /// 两段都各自 try/catch：守藏跑在 `BeforeFlush`（回合末弃牌前）的钩子里，
    /// **任何异常都不能让整条回合结算挂掉**——2026-11-25 的"幻象分身在手里结束回合卡死"
    /// 就是这里抛 `MissingMethodException`（按 0.111 参考程序集编的 dll 跑在 0.113/0.114 本体上，
    /// `CreatureCmd.Damage` 的 7 参集合重载被删了），异常杀掉 turn loop，
    /// 本体报 "turn loop died … combat is stuck until the room is restarted"。
    /// 并入主模组后改走 <see cref="EngineCompat.DamageAsync"/>：运行时按版本选重载
    /// （0.111 用 7 参，0.113+ 用带 ModifyDamageHookType 的 8 参），这里再兜一层 try/catch。
    /// </summary>
    protected override async Task OnHoardRetainedAsync(PlayerChoiceContext choiceContext)
    {
        if (Owner is not { } owner || CombatState is not { } state) return;

        MainFile.Logger.Info($"[{MainFile.ModId}] 幻象分身守藏：开始（{owner.NetId}）");

        try
        {
            await CombatFlourish.MirrorCast(owner.Creature, state.HittableEnemies);
            await EngineCompat.DamageAsync(
                choiceContext, state.HittableEnemies, DynamicVars.Damage.BaseValue,
                ValueProp.Unpowered, owner.Creature, this, null);
            MainFile.Logger.Info($"[{MainFile.ModId}] 幻象分身守藏：伤害结算完成");
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 幻象分身守藏：伤害结算失败（继续塞复制）: {e}");
        }

        try
        {
            CardModel copy = CreateClone();
            MainFile.Logger.Info($"[{MainFile.ModId}] 幻象分身守藏：复制已创建（{copy.Id.Entry}）");

            CardPileAddResult added = await CardPileCmd.AddGeneratedCardToCombat(
                copy, PileType.Draw, owner, CardPilePosition.Random);
            MainFile.Logger.Info($"[{MainFile.ModId}] 幻象分身守藏：复制已入抽牌堆（success={added.success}）");

            //飞牌动画照本工程 CardPileFx 的成对约定：`AddGeneratedCardToCombat` 只负责塞牌堆、**不出视觉**，
            //必须补 `PreviewCardPileAdd`，否则复制"凭空出现"、顶栏抽牌堆数字也不涨
            //（引擎的 `CardAddFinished` 在飞牌动画落地时才广播，牌堆计数器订阅的就是它）。
            //再用 `Cmd.Wait` 等它落地，免得被紧随其后的弃牌动画顶掉。
            //这里跑在 BeforeFlush（回合末弃牌前），时长比 CardPileFx 的默认值短一些，别拖慢结束回合。
            //（2026-12-08 作者：复制动画再快一点——停留 0.6→0.3s、等待 0.8→0.5s，
            // 仍满足 CardPileFx 约定的 wait ≥ previewTime + 0.2。）
            if (added.success) CombatFlourish.MirrorCopy(owner.Creature);
            CardCmd.PreviewCardPileAdd(added, 0.3f);
            await Cmd.Wait(0.5f);
        }
        catch (Exception e)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 幻象分身守藏：复制入抽牌堆失败: {e}");
        }
    }
}
