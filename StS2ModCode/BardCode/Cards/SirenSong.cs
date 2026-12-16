using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 靡靡之音（Siren Song）——1 费能力（稀有）。
/// 打出时所有敌人立刻失去 1 点力量（**无条件**，普通版与升级版都有）。
/// <c>[gold]降调[/gold]：回合开始时，所有敌人失去 N 点力量</c>——**只有本牌作为降调打出**
/// （耗能低于上一张打出的牌）才挂上这个每回合的状态。
/// 升级**不加数值、也不降费**，改为给**「保留」**（2026-09-30 作者裁定）。
///
/// 一张慢性的群体破防：打出先削一刀，之后每回合都在削敌人的攻击力，打得越久越明显。
/// 「失去力量」是对本体 <c>StrengthPower</c> 应用负数，敌人力量可以被压到负值
/// （负力量 = 攻击时反而掉伤害）。
///
/// 【数值口径】原先升级涨的是"每回合扣几点"（1 → 2）且费用固定 1 费；2026-09-26 改成
/// **每回合恒为 1 点** + **打出时一次性再扣 1 点**（两张版本相同）。
/// 2026-09-30 再改：**费用降到 1 费且两版相同**，升级从"降费"改成给**「保留」**。
/// 每回合那个数存 <c>PowerVar&lt;SirenSongPower&gt;</c>，打出时按 DynamicVar 施加；
/// 打出时那一刀是固定值，见 <see cref="OnPlayStrengthLoss"/>。
///
/// 【降调口径（2026-09-30 作者裁定）】"每回合开始扣力量"那半句改成**降调的条件效果**——
/// 降调是**打出时**的判定（本牌耗能低于上一张），所以落点在"挂不挂 power"：
/// 不是降调打出就只吃到打出时那一刀、不挂 state。⚠️ 打出时那一刀**不**受降调影响（它是另一句）。
///
/// 层数即强度：打第二张会叠上去，变成每回合 2 点。
///
/// 每回合的部分落在 <see cref="SirenSongPower"/> 上；
/// 打出时的部分与本模组遗物「塞壬竖琴」同款（遍历存活敌人逐个施加负数）。
/// </summary>
public sealed class SirenSong : BardCard
{
    /// <summary>与 power 同名（DynamicVars 的键 = 状态类名）。</summary>
    private const string AmountKey = "SirenSongPower";

    /// <summary>打出时的一次性群体扣力（固定 1，普通版/升级版相同）。</summary>
    private const decimal OnPlayStrengthLoss = 1m;

    /// <summary>
    /// 牌面写着「[gold]降调[/gold]：回合开始时…」，所以带上降调关键词（2026-09-30）：
    /// 关键词角标、hover 说明、以及"本牌此刻正好是降调"的**蓝色边框提示**都靠它。
    /// 注意**机制不读这个关键词**——触发判定是 <see cref="BardCard.IsDownbeat"/> 的费用比较
    /// （本牌耗能低于上一张打出的牌），声明关键词纯粹是显示层。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [BardKeywords.Downbeat];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new PowerVar<SirenSongPower>(1m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
    [
        HoverTipFactory.FromPower<StrengthPower>()
    ];

    public SirenSong()
        : base(1, CardType.Power, CardRarity.Rare, TargetType.Self)
    {
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        await CreatureCmd.TriggerAnim(Owner.Creature, "PowerUp", Owner.Character.PowerUpAnimDelay);

        //打出时：所有敌人**立刻**失去 1 点力量（一次性；每回合那 1 点由 power 负责）。
        //**普通版与升级版都有这一刀、且不受降调影响**——它是无条件的那一句（2026-09-26 作者裁定）。
        if (CombatState is not { } combatState) return;

        List<Creature> enemies =
            [.. combatState.GetOpponentsOf(Owner.Creature).Where(e => e.IsAlive)];

        foreach (Creature enemy in enemies)
        {
            await PowerCmd.Apply<StrengthPower>(choiceContext, enemy,
                -OnPlayStrengthLoss, Owner.Creature, this);
        }

        //「降调：回合开始时，所有敌人失去 N 点力量」——**只有本牌作为降调打出**（耗能低于上一张）
        //才挂上这个状态（2026-09-30 作者裁定：把"每回合开始扣力量"那句改成降调的条件效果）。
        //
        //走 TriggerDownbeat 而不是自己判 IsDownbeat：前者除了判定，还会把这次降调**广播**给所有
        //联动方（休止符 / 强音 / 安魂曲、余音绕梁、手鼓），与其它带降调的牌同一口径。
        await TriggerDownbeat(choiceContext, cardPlay, async _ =>
        {
            await PowerCmd.Apply<SirenSongPower>(choiceContext, Owner.Creature,
                DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
        });
    }

    /// <summary>滑弦强制触发：降调 = 挂上每回合扣力量的状态。</summary>
    public override async Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Downbeat) return;

        await PowerCmd.Apply<SirenSongPower>(choiceContext, Owner.Creature,
            DynamicVars[AmountKey].BaseValue, Owner.Creature, this);
    }

    /// <summary>升级：只有费用 2 → 1（每回合那个数与打出时那一刀都不变）。</summary>
    /// <summary>
    /// 升级：**不再降费**（费用 2026-09-30 起两版都是 1 费），改为给「保留」（作者裁定，
    /// 与「血针」同一套口径：「升级后才获得」的关键词走 AddKeyword）。
    ///
    /// 「保留」是**内置关键词**，角标由引擎渲染、描述文本里不用写。
    /// </summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }
}
