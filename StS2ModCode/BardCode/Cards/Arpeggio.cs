using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 琶音（Arpeggio）——1 费技能，**先古（Ancient）**稀有度。
/// 获得 4 点格挡三次。降调：所有敌人获得 1（2）层虚弱，并失去 1（2）点力量。
/// 升调：所有敌人获得 1（2）层易伤，自身获得 1（2）点力量。
///
/// 只能由先古遗物**古老牙齿**（ArchaicTooth）把初始牌「和弦」变形而来，
/// 不进任何卡牌奖励——与瘟疫医生的狂毒同一套路（见那张卡的注释）。
/// 映射表是本体写死的，靠 <see cref="Patches.ArchaicToothChordPatch"/> 补一条进去。
///
/// 相对「和弦」的成长：格挡从 3×2 段变 4×3 段（**升级不加格挡**，设计稿里那个 4 没有括号），
/// 两种旋律从"各给 1 层 debuff"变成"给层数 + 动力量"——
/// 降调压敌人的输出，升调抬自己的输出，两个方向对称。
///
/// 「失去力量」就是对本体 <c>StrengthPower</c> 应用**负数**（与副歌、本体 Resonance 同一写法）：
/// <c>PowerCmd.Apply</c> 只跳过 0，负数会正常结算完，敌人力量可以被压到负值。
/// </summary>
public sealed class Arpeggio : BardCard
{
    /// <summary>格挡段数（设计稿里的"3次"，不随升级变化）。</summary>
    private const int BlockTimes = 3;

    /// <summary>升调 / 降调。描述里手写金色关键词（游戏不会自动追加）。</summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords =>
        [BardKeywords.Upbeat, BardKeywords.Downbeat];

    public override bool GainsBlock => true;

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<WeakPower>(),
        HoverTipFactory.FromPower<VulnerablePower>(),
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    /// <summary>力量只有一个变量：敌人的"失去"与自己的"获得"数值相同，卡面复用同一个占位符。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new BlockVar(4m, ValueProp.Move),
        new PowerVar<WeakPower>(1m),
        new PowerVar<VulnerablePower>(1m),
        new PowerVar<StrengthPower>(1m)
    ];

    public Arpeggio()
        : base(1, CardType.Skill, CardRarity.Ancient, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //三段格挡分开结算（"获得格挡三次"）。韵律会对这三段分别加成，
        //这与活力作用于多段攻击的行为一致（和弦两段是同理）。
        for (int i = 0; i < BlockTimes; i++)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }

        if (CombatState is not { } combatState) return;

        decimal weak = DynamicVars["WeakPower"].BaseValue;
        decimal vulnerable = DynamicVars["VulnerablePower"].BaseValue;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;

        //降调：费用比上一张牌更低 → 所有敌人虚弱 + 掉力量。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, Owner.Creature, this);
                await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -strength, Owner.Creature, this);
            }
        });

        //升调：费用比上一张牌更高 → 所有敌人易伤 + 自己涨力量。
        //自己的那份只结算一次（不随敌人数量重复），所以放在循环外面。
        await TriggerUpbeat(choiceContext, cardPlay, async _ =>
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, vulnerable, Owner.Creature, this);
            }

            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, strength, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：降调 = 全体虚弱 + 掉力量；升调 = 全体易伤 + 自己涨力量。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (CombatState is not { } combatState) return;

        decimal weak = DynamicVars["WeakPower"].BaseValue;
        decimal vulnerable = DynamicVars["VulnerablePower"].BaseValue;
        decimal strength = DynamicVars["StrengthPower"].BaseValue;

        if (keyword == BardKeywords.Downbeat)
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                //强制旋律（滑弦）不是"打出"：对敌减益的 cardSource 传 null（见 MagicStone 守藏同款注释）。
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weak, Owner.Creature, null);
                await PowerCmd.Apply<StrengthPower>(choiceContext, enemy, -strength, Owner.Creature, null);
            }
        }
        else if (keyword == BardKeywords.Upbeat)
        {
            foreach (Creature enemy in combatState.HittableEnemies)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, enemy, vulnerable, Owner.Creature, null);
            }

            await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, strength, Owner.Creature, this);
        }
    }

    /// <summary>升级：虚弱 / 易伤 / 力量三项各 +1（设计稿里的 `1（2）`），格挡不变。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars["WeakPower"].UpgradeValueBy(1m);
        DynamicVars["VulnerablePower"].UpgradeValueBy(1m);
        DynamicVars["StrengthPower"].UpgradeValueBy(1m);
    }
}
