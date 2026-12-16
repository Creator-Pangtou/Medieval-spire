using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.BardCode.Character;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Relics;

/// <summary>
/// 手鼓（Tambourine）——吟游诗人的稀有遗物。
/// 显示名是「手鼓 / Hand Drum」：原名「铃鼓」与本体遗物「三角铃鼓」（Ringing Triangle）字面相近，
/// 故按**撞名改名**口径只换显示名——类名 `Tambourine`、id `STS2MOD-TAMBOURINE`、
/// 图标名 `tambourine.png` 一律不动（改这些会连带断掉本地化键与卡图）。
/// 每回合，你第一次把「升调」「降调」各触发一次时，获得 1 点力量与 1 点敏捷。
/// （2026-09-26 去掉了「落幕」那一档：要凑齐三个关键词偏难，收窄成"一升一降"这一对。）
///
/// **机制照原版「彩虹戒指」（RainbowRing，稀有：每回合第一次打出攻击/技能/能力各一张时 +1 力量 +1 敏捷）**，
/// 逐条对应：三个计数器（两个"是否已触发"标志 + "本回合已激活次数"）+ 回合开始时清零 +
/// 凑齐即 Flash() 并施加两个 power + 激活后本回合不再触发 + `Status` 点亮顶栏图标。
/// 区别只在"凑什么"：它数的是牌的类型，本遗物数的是**旋律关键词里的升调与降调**。
///
/// 【触发来源】走 <see cref="Utils.MelodyHelper.BroadcastMelodyTriggered"/> 这条广播链
/// （覆写 <see cref="BardRelic.OnMelodyTriggered"/>）——牌在结算升调/降调/落幕时**逐次**广播，
/// 所以合奏形态下同一张牌连发多次也只算"这一次已经触发过"，用布尔量最省事。
/// **落幕虽然也会广播过来，但本遗物不认它**（`keyword` 不是升/降调就直接返回）。
/// 这也意味着：**由别的牌引发的触发同样算数**（交响曲抽出的乐曲、重复曲的复制…），
/// 与升调/降调本身的判定口径一致。
///
/// 【每回合一次】计数器是普通字段（不落存档——它们是回合内的临时状态，战斗结束/回合开始各清一次；
/// 与彩虹戒指、口罩同一处理）。清零放在 <c>BeforeSideTurnStart</c> 且用
/// <c>participants.Contains(Owner.Creature)</c> 过滤，保证**只在自己回合开始时**清
/// （敌方回合开始不该把本回合的进度抹掉）。
/// </summary>
[Pool(typeof(BardRelicPool))]
public sealed class Tambourine : BardRelic
{
    //两个关键词本回合是否已触发（合奏形态下会连发多次，布尔量即可）。
    private bool _upbeatTriggeredThisTurn;
    private bool _downbeatTriggeredThisTurn;

    //本回合已激活次数（彩虹戒指同款：>0 就不再累加计数、也不再触发）。
    private int _activationsThisTurn;

    /// <summary>稀有：进战利品池按 17% 掷骰。</summary>
    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>描述里的 {StrengthPower} / {DexterityPower} 取自这里。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<StrengthPower>(1m),
        new PowerVar<DexterityPower>(1m)
    ];

    /// <summary>两种收益各挂一条 power 说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>(),
        HoverTipFactory.FromPower<DexterityPower>()
    ];

    /// <summary>自己回合开始时清零（含点亮状态）。敌方回合开始不清——那会抹掉本回合的进度。</summary>
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side,
        IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (!participants.Contains(Owner.Creature)) return Task.CompletedTask;

        Reset();
        return Task.CompletedTask;
    }

    /// <summary>战斗结束再清一次，免得残余状态带到下一场（彩虹戒指同款）。</summary>
    public override Task AfterCombatEnd(CombatRoom room)
    {
        Reset();
        return Task.CompletedTask;
    }

    /// <summary>任何一个旋律关键词被触发时调用（详见类注释）。</summary>
    public override async Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword)
    {
        //本回合已经拿过了：不再计数（彩虹戒指同款——激活后本回合彻底停摆）。
        if (_activationsThisTurn > 0) return;

        if (keyword == BardKeywords.Upbeat) _upbeatTriggeredThisTurn = true;
        else if (keyword == BardKeywords.Downbeat) _downbeatTriggeredThisTurn = true;
        else return;   //落幕/乐曲/回声与本遗物无关（落幕 2026-09-26 起不再计入）

        if (!(_upbeatTriggeredThisTurn && _downbeatTriggeredThisTurn)) return;

        Flash();

        //遗物没有卡牌来源，最后一个参数传 null（层数 >0，不会被 Apply 流程跳过）。
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature,
            DynamicVars["StrengthPower"].BaseValue, Owner.Creature, null);
        await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature,
            DynamicVars["DexterityPower"].BaseValue, Owner.Creature, null);

        _activationsThisTurn++;
        Status = RelicStatus.Active;   //顶栏图标点亮，回合开始时归位
    }

    private void Reset()
    {
        _upbeatTriggeredThisTurn = false;
        _downbeatTriggeredThisTurn = false;
        _activationsThisTurn = 0;
        Status = RelicStatus.Normal;
    }
}
