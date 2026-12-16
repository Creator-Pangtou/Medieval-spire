using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.BardCode.Character;
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.BardCode.Keywords;
using StS2Mod.BardCode.Powers;
using StS2Mod.BardCode.Utils;

namespace StS2Mod.BardCode.Cards;

/// <summary>
/// 吟游诗人的卡牌基类：统一处理卡图路径、角色池归属，以及四个旋律机制（韵律/升调/降调/落幕）。
/// [Pool] 标记在此（继承链可被分析器识别），所有吟游诗人卡自动归入 BardCardPool。
/// 新建卡牌时继承这个类（而不是直接继承 CustomCardModel）。
/// </summary>
[Pool(typeof(BardCardPool))]
public abstract class BardCard(int cost, CardType type, CardRarity rarity, TargetType target, bool showInCardLibrary = true) :
    CustomCardModel(cost, type, rarity, target, showInCardLibrary)
{
    // 卡图规格：卡面图与大图均为 25:19 横图（1000x760；500x380 也可，会被缩放）。
    // 注意：游戏实际显示的是 big/ 大图路径（CustomPortraitPath），显示窗口为横构图，
    // 竖图会两侧透明留空——所以大图也必须用横图，不能用 606x852 竖图。
    // 这里路径约定：BardMod/images/card_portraits/{卡牌名}.png
    // 文件名取自卡牌的 Id（注册键），会自动转小写。
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();

    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    public override string BetaPortraitPath =>
        $"beta/{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    // ───────────────────────── 提示色 ─────────────────────────

    /// <summary>升调就绪的边框色：橙色（红色已被游戏本体占用于其它语义，避开）。</summary>
    public static readonly Color UpbeatBorderColor = new("ff8c1a");

    /// <summary>
    /// 降调就绪的边框色：**银白**（#e8f1ff，带一点冷色偏蓝，与「降」的冷调一致）。
    ///
    /// ⚠️ 别改回蓝色系：这条提示是"借本体的高亮节点再改色"，而本体可打出牌的边框色是
    /// <c>NCardHighlight.playableColor = #00F4FC</c>（青蓝）——原先用的 #3fa9ff 与它几乎同族，
    /// 结果**降调提示在手牌里根本看不出来**（玩家报过）。
    /// 银白是**中性色**：本体那条青蓝（可打出）、金 #FFC800、红 #D40054，
    /// 与本模组的升调橙 #ff8c1a、落幕紫 #b07cff 全都是带色相的，
    /// 中性白与它们任何一个都不会混。
    /// </summary>
    public static readonly Color DownbeatBorderColor = new("e8f1ff");

    /// <summary>落幕就绪的边框色：紫色（画在能量图标处，与边框提示可共存）。</summary>
    public static readonly Color FinaleBorderColor = new("b07cff");

    // ───────────────────────── 旋律机制 ─────────────────────────

    /// <summary>
    /// 该玩家打出的上一张牌的费用；本场战斗还没打过牌时为 null。
    /// 直接查战斗历史，不缓存——手牌预览会在没有任何钩子触发的情况下反复求值。
    /// </summary>
    protected int? PreviousCost => Owner is { } player ? MelodyHelper.GetPreviousCost(player) : null;

    /// <summary>
    /// 本牌此刻若打出去，会实际支付多少能量（手牌预览用）。
    /// 与实际打出时的 <c>cardPlay.Resources.EnergyValue</c> 口径一致，
    /// 都是「这张牌这次打出时的费用」而非原始费用。
    /// </summary>
    public int PreviewCost => EnergyCost.GetAmountToSpend();

    /// <summary>
    /// 本牌费用是否**恒定**（免疫一切增减费效果）。默认 false。
    ///
    /// 覆写为 true 的牌（如完美谢幕）靠 <c>TryModifyEnergyCostInCombatLate</c> 把自己的费用钉死，
    /// 因此**任何试图改它费用的效果都会静默失败**——效果照常"写入"，值却在读取时被钉回。
    /// 别的牌在与它交互前应当先查这个标记，免得白白付出代价（舞步就是踩过这个坑的）。
    /// </summary>
    public virtual bool HasFixedCost => false;

    /// <summary>
    /// 本牌是否带某个关键词。
    ///
    /// 用「本地关键词」（初始化关键词 + AddKeyword 加上的 - RemoveKeyword 去掉的），
    /// 而**不是**只看 CanonicalKeywords——设计稿里 <c>（关键词）</c> 表示"升级后才获得"
    /// （如舞步的保留、变调的固有都走 AddKeyword），只看初始化关键词会让那种写法静默失效。
    ///
    /// 也**不用** <c>card.Keywords</c>：那个还会把全局来源（如 HexPower 给的虚无）算进来，
    /// 且每次求值都要遍历全部战斗钩子监听者——这个属性会被卡面每帧读取（边框/紫环提示），
    /// 代价太大。本地来源不跑钩子，且已经覆盖了升级获得的场景。
    /// </summary>
    protected bool HasKeyword(CardKeyword keyword)
        => MelodyHelper.HasLocalKeyword(this, keyword);

    /// <summary>升调是否就绪：本牌费用高于上一张牌。没有上一张牌时不算就绪。</summary>
    public bool UpbeatReady =>
        HasKeyword(BardKeywords.Upbeat) && PreviousCost is { } previous && PreviewCost > previous;

    /// <summary>降调是否就绪：本牌费用低于上一张牌。费用相等时升调/降调都不就绪。</summary>
    public bool DownbeatReady =>
        HasKeyword(BardKeywords.Downbeat) && PreviousCost is { } previous && PreviewCost < previous;

    /// <summary>
    /// 落幕是否就绪：当前剩余能量恰好等于本牌费用，即打出后正好把能量花光。
    /// 手牌里的能量尚未扣除，所以直接用当前能量比较；OnPlay 里能量已扣，改用 IsFinale。
    ///
    /// ⚠️ 必须门控"在战斗中"：`PlayerCombatState` 是**跨战斗存活**的（每场战斗只 Reset，
    /// 不重建），战斗外它的 `Energy` 是个残留值。0 费又带落幕的牌（如新章）会在战斗外
    /// 满足 `0 == 0`，从而在卡牌奖励界面错误地亮起紫环。
    /// </summary>
    public bool FinaleReady =>
        HasKeyword(BardKeywords.Finale)
        && CombatState is not null
        && Owner?.PlayerCombatState is { } state
        && state.Energy == PreviewCost;

    /// <summary>
    /// 本牌此刻该点亮的边框色：升调橙 / 降调蓝，都没就绪返回 null。
    /// 升调和降调在数学上互斥（严格大于 / 严格小于），不可能同时就绪。
    /// </summary>
    public Color? MelodyBorderColor
    {
        get
        {
            if (UpbeatReady) return UpbeatBorderColor;
            if (DownbeatReady) return DownbeatBorderColor;
            return null;
        }
    }

    /// <summary>
    /// 借用游戏本体的金色边框机制把高亮显示出来——颜色随后由
    /// CardMelodyHintPatch 按升调/降调覆盖成橙/蓝。
    /// （游戏只有金/红两个内置色，够不着橙/蓝/紫，所以只能借机制、自己上色。）
    /// </summary>
    protected override bool ShouldGlowGoldInternal => UpbeatReady || DownbeatReady;

    // ─────────────────── 实际打出时的判定（OnPlay 用） ───────────────────

    /// <summary>
    /// 本张牌**这次打出时的费用**——三个旋律机制（升调/降调/落幕）统一用这个口径。
    ///
    /// 取的是 <c>Resources.EnergyValue</c> 而**不是** <c>EnergySpent</c>。两者只在一种情况下不同：
    /// **自动打出**（乐曲）时 `EnergySpent` 被引擎写死为 0，而 `EnergyValue` 仍是牌面费用——
    /// 这正是 `ResourceInfo` 官方注释所举的例子（"auto-play a 3-energy-cost card"）。
    /// 手动打出时两者恒等（`PlayCardAction` 里就是 `EnergySpent = item, EnergyValue = item`），
    /// 所以对普通出牌而言这个选择是**零差异**的，被减费的牌也照样是减后费用。
    ///
    /// 为什么必须用 EnergyValue：卡面预览（<see cref="FinaleReady"/> 等）用的是
    /// <see cref="PreviewCost"/> = 这张牌的费用。若结算时改读 `EnergySpent`，
    /// 一张 3 费乐曲牌会在你有 3 能量时亮起落幕紫环，真抽出来却不触发——卡面与实际互相打脸。
    /// </summary>
    protected static int PlayedCost(CardPlay cardPlay) => cardPlay.Resources.EnergyValue;

    /// <summary>
    /// 结算时的「上一张牌」= 最近**开始打出**的那张，**排除自己**（自己那张已经记进 Started 了）。
    /// 手牌预览那条路径（<see cref="UpbeatReady"/> / <see cref="DownbeatReady"/>）没有"自己"，用 <see cref="PreviousCost"/>。
    /// </summary>
    private int? PreviousCostBefore(CardPlay cardPlay)
        => Owner is { } player ? MelodyHelper.GetPreviousCost(player, cardPlay) : null;

    /// <summary>升调：本牌费用 **高于** 上一张牌费用时成立。没有上一张牌时不触发。</summary>
    protected bool IsUpbeat(CardPlay cardPlay)
        => PreviousCostBefore(cardPlay) is { } previous && PlayedCost(cardPlay) > previous;

    /// <summary>降调：本牌费用 **低于** 上一张牌费用时成立。费用相等时不触发。</summary>
    protected bool IsDownbeat(CardPlay cardPlay)
        => PreviousCostBefore(cardPlay) is { } previous && PlayedCost(cardPlay) < previous;

    /// <summary>
    /// 落幕：打出前剩余能量恰好等于本牌费用——也就是"这张牌正好把你的能量花光"。
    ///
    /// ⚠️ 时序：OnPlay 执行时能量已经扣掉了（SpendResources 在 OnPlayWrapper 之前），
    /// 所以要用「当前剩余 + 本张实付」还原出打出前的剩余能量再比较。
    /// 自动打出的牌实付为 0，这个还原天然成立（当前剩余就是打出前的剩余）。
    /// </summary>
    protected bool IsFinale(CardPlay cardPlay)
    {
        if (Owner?.PlayerCombatState is not { } state) return false;

        // 精炼混沌这类"整批从抽牌堆连续自动打出"的效果：整批共用批次开始前的能量。
        // 否则前一张牌改能量（例如新章的落幕回能）会把后面牌的判定打掉。
        int energyBefore = cardPlay.IsAutoPlay
            && AutoPlayEnergySnapshot.TryGet(Owner, out int batchEnergy)
                ? batchEnergy
                : state.Energy + cardPlay.Resources.EnergySpent;

        int cost = PlayedCost(cardPlay);
        return energyBefore == cost;
    }

    // ─────────────────── 触发次数与联动（合奏形态） ───────────────────

    /// <summary>
    /// 本次打出时升调/降调/落幕各结算几次：基础 1 次，每层「合奏形态」+1（可叠加）。
    /// 照瘟疫医生 MasteryHelper.GetTicks 的范式——机制不集中在某个钩子里，
    /// 靠每张卡在自己的 OnPlay 里循环消费这个次数。
    /// </summary>
    protected int MelodyTicks => Owner is { } owner ? MelodyHelper.GetTriggerTicks(owner.Creature) : 1;

    /// <summary>升调触发：条件成立则把 effect 执行 MelodyTicks 次，每次各广播一次给联动牌。</summary>
    protected async Task TriggerUpbeat(PlayerChoiceContext choiceContext, CardPlay cardPlay, Func<int, Task> effect)
        => await TriggerMelody(choiceContext, IsUpbeat(cardPlay), BardKeywords.Upbeat, effect);

    /// <summary>降调触发。</summary>
    protected async Task TriggerDownbeat(PlayerChoiceContext choiceContext, CardPlay cardPlay, Func<int, Task> effect)
        => await TriggerMelody(choiceContext, IsDownbeat(cardPlay), BardKeywords.Downbeat, effect);

    /// <summary>落幕触发。</summary>
    protected async Task TriggerFinale(PlayerChoiceContext choiceContext, CardPlay cardPlay, Func<int, Task> effect)
        => await TriggerMelody(choiceContext, IsFinale(cardPlay), BardKeywords.Finale, effect);

    /// <summary>
    /// 「滑弦」随机触发手牌中的旋律效果时走这里：**不打出这张牌**，只执行它的
    /// 升调/降调/落幕效果文本。默认空实现（没有可独立执行效果的牌，例如只有全局
    /// 监听方的「强音」/「安魂曲」，仍会通过 ForceTriggerMelody 的广播触发监听效果）。
    ///
    /// 子类覆写时用 <paramref name="play"/> 取目标（滑弦会为需要目标的牌随机选一个）；
    /// 不要在这里检查费用条件——调用方已经决定强制触发哪个关键词。
    /// </summary>
    public virtual Task TriggerMelodyEffect(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
        => Task.CompletedTask;

    /// <summary>
    /// 「滑弦」用：强制触发本牌某个旋律关键词（不检查升调/降调/落幕条件），
    /// 执行 <see cref="TriggerMelodyEffect"/> 并按合奏形态逐次广播。
    /// 只在牌拥有该关键词时生效。
    /// </summary>
    public async Task ForceTriggerMelody(
        PlayerChoiceContext choiceContext, CardKeyword keyword, CardPlay? play)
    {
        if (keyword != BardKeywords.Upbeat
            && keyword != BardKeywords.Downbeat
            && keyword != BardKeywords.Finale)
        {
            return;
        }

        if (!HasKeyword(keyword)) return;

        await TriggerMelody(choiceContext, true, keyword,
            _ => TriggerMelodyEffect(choiceContext, keyword, play));
    }

    /// <summary>
    /// 「判条件 → 循环结算 N 次 → 逐次广播联动」收在一处，避免每张卡各自记着写循环和广播。
    /// effect 的参数是本次是第几次（0 起），需要按次数递增的卡可以用它。
    ///
    /// ⚠️ 广播**在循环里**，每次触发各发一次。曾经放在循环外（整张牌只广播一次），
    /// 那样合奏形态下卡自己的效果结算了 N 次、联动牌却只被通知一次——
    /// 余音绕梁只回 1 点能量，与"落幕额外触发一次"的语义不符。
    /// </summary>
    private async Task TriggerMelody(PlayerChoiceContext choiceContext, bool triggered, CardKeyword keyword, Func<int, Task> effect)
    {
        if (!triggered) return;
        if (Owner is not { } owner) return;
        MedievalSpire.CardEffects.BardCoda.Entry.Finale(this);

        //tick 数在这一刻定死（合奏形态的层数在整次结算期间不该变）。
        int ticks = MelodyTicks;

        for (int i = 0; i < ticks; i++)
        {
            await effect(i);
            await MelodyHelper.BroadcastMelodyTriggered(choiceContext, owner, keyword);
        }
    }

    /// <summary>
    /// 单独广播一个旋律关键词——供「一张牌同时带多个关键词、要分别计数」的卡使用
    /// （如泛音：升调/降调/落幕每成立一个就多打一次，所以不能用只认单个关键词的 Trigger* 包装；
    /// 而且确实成立的那些都要逐个广播出去，否则余音绕梁/休止符收不到）。
    /// TriggerUpbeat 那三个包装内部已经含广播，别重叠使用。
    ///
    /// 与 Trigger* 那三个包装口径一致：**按 MelodyTicks 逐次广播**。
    /// 合奏形态下每个成立的关键词都对应 MelodyTicks 次真实触发，联动牌就该被通知同样多次。
    /// </summary>
    protected async Task BroadcastMelody(PlayerChoiceContext choiceContext, CardKeyword keyword, bool triggered)
    {
        if (!triggered) return;
        if (Owner is not { } owner) return;

        int ticks = MelodyTicks;

        for (int i = 0; i < ticks; i++)
        {
            await MelodyHelper.BroadcastMelodyTriggered(choiceContext, owner, keyword);
        }
    }

    /// <summary>
    /// 任何旋律触发（升调/降调/落幕）时的回调——供「休止符」这类联动牌覆写。
    /// 由 <see cref="MelodyHelper.BroadcastMelodyTriggered"/> 调用；默认什么都不做。
    /// 注意它是**广播**：每张牌都会收到，自己按 keyword 筛需要的。
    /// </summary>
    public virtual Task OnMelodyTriggered(PlayerChoiceContext choiceContext, CardKeyword keyword) => Task.CompletedTask;

    // ───────────────────────── 攻击起手式 ─────────────────────────

    /// <summary>
    /// "从这张牌打出的攻击"的统一起手式。
    ///
    /// 存在的唯一理由：**0.111 的 <c>FromCard</c> 多了一个 <c>CardPlay</c> 参数**
    /// （0.107 是单参）。全模组的攻击都走这里，参数差异就只在这一个地方处理，
    /// 而不是散在十几张卡里各写一次 <c>#if</c>。
    ///
    /// 用法：<c>await Attack(DynamicVars.Damage.BaseValue, cardPlay).Targeting(t).WithHitFx(...).Execute(ctx);</c>
    /// </summary>
    protected AttackCommand Attack(decimal damagePerHit, CardPlay cardPlay)
    {
        AttackCommand command = DamageCmd.Attack(damagePerHit);
        return command.FromCard(this, cardPlay);
    }

    // ──────────────────── 伤害加成（两棵树签名一致） ────────────────────

    /// <summary>
    /// 子类在这里加**额外伤害**（返回 0 表示不加），<see cref="DamageMultiplicative"/> 是倍率（返回 1 表示不变）。
    ///
    /// 存在理由与 <see cref="Attack"/> 完全一样：0.111 的 <c>ModifyDamageAdditive</c> /
    /// <c>ModifyDamageMultiplicative</c> 多了第 6 参 <c>CardPlay?</c>。若每张卡各自覆写引擎钩子，
    /// 就得在每张卡里各写一次 <c>#if BETA</c>，树间差异会从 3 个文件涨到一大片。
    /// 在这里统一转接后，子类只覆写下面这两个**签名恒定**的方法。
    ///
    /// 参数里的 <paramref name="cardPlay"/> 是**预览/结算的判据**：
    ///  - <c>null</c> = 卡面预览（`DamageVar.UpdateCardPreview` 走 <c>Hook.ModifyDamage(...)</c>，
    ///    此时 cardPlay 为空）——所以预览里必须用 <see cref="DownbeatReady"/> 这类就绪属性，
    ///    而不是 <c>IsDownbeat(cardPlay)</c>；
    ///  - 非空 = 真的在结算这次打出。
    ///
    /// 另外 <c>cardSource</c> 也要自己确认等于 <c>this</c>——钩子是对全场每个模型各问一次的。
    /// </summary>
    protected virtual decimal DamageAdditive(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => 0m;

    /// <inheritdoc cref="DamageAdditive"/>
    protected virtual decimal DamageMultiplicative(
        Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => 1m;

    //⚠️ 这里**只准**返回"这张牌自己的"倍率，绝不能在这里乘任何**全场性**的倍率（如慢板）。
    //本方法是**每张牌各被问一次**的：Hook.ModifyDamageInternal 的乘法循环是
    //`foreach (listener) num *= listener.ModifyDamageMultiplicative(...)`，而
    //CombatState.IterateHookListeners() 把牌堆里的每一张牌都算作监听者 ——
    //在这里查一个全局倍率会被乘上「牌堆里吟游攻击牌的张数」次（2^96 就超过
    //decimal.MaxValue → OverflowException 抛在 deferred 的手牌刷新里 → 手牌不更新、卡死）。
    //全场性的倍率必须由**单实例模型**（power / 遗物，如 SforzandoPower）自己返回。
    //子类要乘自己的倍率，覆写上面的 `DamageMultiplicative`（那里有 `cardSource == this` 的语境）。
    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => DamageAdditive(target, amount, props, dealer, cardSource, cardPlay);

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => DamageMultiplicative(target, amount, props, dealer, cardSource, cardPlay);

    // ───────────────────────── 乐曲（抽到自动打出） ─────────────────────────

    /// <summary>
    /// 带「乐曲」关键词的牌被抽到时立刻自动打出。
    ///
    /// 为什么不需要 power、也不需要 Harmony 补丁：
    /// `CombatState.IterateHookListeners()` 会把**每个牌堆里的每一张牌**都算作战斗钩子监听者，
    /// 所以卡自己就能收到"有牌被抽到了"的通知，只需确认抽到的是不是自己。
    /// 游戏本体的 Void / KinglyKick / KinglyPunch 都是这个写法。
    ///
    /// 用 Early 版本（与地狱狂徒 HellraiserPower 一致）：它先于 AfterCardDrawn 结算，
    /// 避免别家"抽牌后"效果先对手里这张牌做点什么（如 ConfusedPower 随机费用）。
    ///
    /// 自动打出走 CardCmd.AutoPlay，要点：
    ///  · **不扣能量**（它内部写死 `Resources.EnergySpent = 0`），也不检查能量够不够；
    ///  · 但 `Resources.EnergyValue` 仍是**牌面费用**——三个旋律机制统一读的是它（见 PlayedCost），
    ///    所以一张 3 费乐曲牌在你有 3 能量时抽到，**落幕会正常触发**，
    ///    与卡面紫环预览一致；它也会作为"上一张牌费用 = 3"参与后续的升调/降调；
    ///  · 仍完整走 BeforeCardPlayed → OnPlay → AfterCardPlayed，
    ///    所以升调/降调/落幕、韵律武装、变奏曲、合奏形态全部照常判定；
    ///  · 需要选目标的牌（TargetType.AnyEnemy）由引擎从 `Rng.CombatTargets` 随机挑一个，多人同步；
    ///  · 不可打出 / 被 ShouldPlay 拦下时，牌会被直接送进结算堆而不是卡在手里。
    ///
    /// 顺带一提：它**不会**把能量花掉，所以落幕触发后你手里还是那么多能量。
    ///
    /// ⚠️ **本覆写只覆盖吟游自家的牌**（它不调 base，所以引擎基类的空实现走不到）。
    /// 别的牌（本体牌 / 别的模组的牌）被「创作」贴上乐曲后同样要自动打出，那条路由
    /// <c>MelodyAutoPlayPatch</c> 顶掉基类实现来兜——两处都调
    /// <see cref="MelodyHelper.AutoPlayDrawnMelody"/>（2026-09-27 补，见那个方法的说明）。
    /// </summary>
    public override async Task AfterCardDrawnEarly(PlayerChoiceContext choiceContext, CardModel card, bool fromHandDraw)
    {
        if (card != this) return;
        if (!HasKeyword(BardKeywords.Melody)) return;

        await MelodyHelper.AutoPlayDrawnMelody(choiceContext, this);
    }

    // ───────────────────────── 回声（打出后回手） ─────────────────────────

    /// <summary>
    /// 带「回声」关键词的牌打出后**回到手牌**。
    ///
    /// 实现方式是覆写"这张牌结算完该去哪一堆"——游戏本体「粒子墙（ParticleWall）」就是这么写的。
    /// 骨架照抄它：**只在 base 给出 Discard 时才改判成 Hand**。
    ///
    /// 于是有两个由"只改 Discard 那一支"派生出来的行为，都是刻意的：
    ///  · **消耗优先**——带消耗的牌 base 返回的是 Exhaust，我们不碰，所以它照常进消耗堆。
    ///    将来若要给某张回声牌加消耗，回声会被消耗盖掉（这正是本体粒子墙的语义）。
    ///  · **能力牌不回手**——能力牌 base 返回 None（离开战斗），也不会被改判。
    ///
    /// 另外两点：
    ///  · 出牌结算时会调一次本方法（在 OnPlay 之前），多段结算（重放附魔等）也只调一次，
    ///    所以"打一次回一次手"，不会回好几次。
    ///  · 手牌满 10 张时引擎会把回手改投弃牌堆（走的还是 CardPileCmd.Add 那条路），属正常行为，
    ///    与休止符回手的处理一致。
    ///
    /// 配套的**费用保底**不在这里，而是 <see cref="TryModifyEnergyCostInCombatLate"/>——
    /// 让回声牌的费用**永远**不低于 1（见那里的说明）。
    /// </summary>
    /// <summary>
    /// **beta（0.111）分支的写法**：归位 API 从"只返回一个 PileType"改成返回
    /// <c>CardLocation(player, pileType, position)</c>，所以这里覆写的是
    /// <c>GetResultLocationForCardPlay</c>。语义与下面的 0.107 版本完全一致——
    /// 仍然只把 Discard 那一支改判成 Hand，消耗 / 能力牌保持原样。
    /// </summary>
    protected override CardLocation GetResultLocationForCardPlay()
    {
        CardLocation location = base.GetResultLocationForCardPlay();

        if (!HasKeyword(BardKeywords.Echo)) return location;

        //⚠️ 成员是**小写**的：0.111 里 CardLocation 是
        //   `record struct CardLocation(Player player, PileType pileType, CardPilePosition position)`
        // （位置参数名即成员名）。写成 PileType 会编译失败。
        if (location.pileType != PileType.Discard) return location;

        return new CardLocation(Owner, PileType.Hand, CardPilePosition.Bottom);
    }

    /// <summary>
    /// 回声牌的**费用保底**：费用永不低于 1 点。
    ///
    /// 为什么必须有：回声牌会回手，一旦被减到 0 费（变调、拨弦，以及将来任何减费效果），
    /// 就能零成本无限反复打出，产生无限数值。
    ///
    /// ⚠️ **这一条不是最终裁决，只是"尽早说一句"**。这个钩子是逐个监听者轮流写同一个变量的
    /// （见 `Hook.ModifyEnergyCostInCombat`），**后写者赢**；监听顺序是「生物能力 → 遗物/药水 → 卡牌」，
    /// 我们并不在最后。曾经把它当成"最后一句话"，结果被排在后面的东西压到 0。
    /// 真正的兜底是 <see cref="Patches.EchoCostFloorPatch"/>（`Hook.ModifyEnergyCostInCombat` 的后置补丁，
    /// 在两轮钩子全部跑完后才动手）——这里保留一份是为了让**卡面着色**那条链
    /// （`CardCostHelper.TryModifyEnergyCostWithHooks`）也算得对。
    ///
    /// 卡面数字会自动跟着变——卡面算费用走的就是这条链，所以被变调减费的回声牌会直接
    /// 显示 1，玩家一眼看得出"减不动"，不会出现"显示 0 却扣 1"的错位。
    ///
    /// ⚠️ 子类若也覆写这个钩子，记得 <c>base.</c> 调一下，否则保底会被整个顶掉。
    /// （完美谢幕也覆写了它，但那张不是回声牌，两者规则不重叠，所以它没调 base。）
    /// </summary>
    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost, out decimal modifiedCost)
    {
        modifiedCost = originalCost;

        if (card != this) return false;
        if (!HasKeyword(BardKeywords.Echo)) return false;
        if (originalCost >= 1m) return false;

        modifiedCost = 1m;
        return true;
    }

    // ─────────────────── 打出后的去处（哪一堆 + 什么位置） ───────────────────

    /// <summary>
    /// 本牌打出后该去哪一堆、放在哪个位置；<c>null</c> = 走引擎默认（弃牌堆底部）。
    /// 「狂想曲」用它把牌**洗回抽牌堆**——位置取 <c>CardPilePosition.Random</c>，
    /// 也就是"洗入"而不是放到底部。
    ///
    /// 为什么走这条钩子而不是 <c>GetResultLocationForCardPlay</c>：
    /// 后者只能决定"哪一堆"、**管不了位置**（引擎固定给 Bottom），
    /// 而"洗入抽牌堆"的关键恰恰是位置随机。
    /// 同理也别把它和「回声」混起来：回声管的是 Discard→Hand，两者互不干涉。
    ///
    /// 本文件（beta 树）是直接写成 0.111 形态的那一份，所以没有 <c>#if</c>；
    /// 主树那份用 <c>#if BETA</c> 二分，两边行为一致。
    /// </summary>
    protected virtual (PileType Pile, CardPilePosition Position)? ResultLocationOverride => null;

    public override CardLocation ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation cardLocation)
    {
        if (card != this) return cardLocation;
        if (ResultLocationOverride is not { } o) return cardLocation;

        return new CardLocation(Owner, o.Pile, o.Position);
    }

    // ───────────────────────── 版本差异：临时复制品 ─────────────────────────

    /// <summary>
    /// 造一张**临时复制品**（「卡农」自动打出上一回合的落幕牌时用）。
    ///
    /// 必须走 <c>CreateDupe</c> 而不是 <c>CreateClone</c>：复制品带 <c>IsDupe</c> 标记，
    /// 打出后按 <c>PileType.None</c> 直接消失；而 clone 是**真牌**，打完会进弃牌堆——
    /// 卡农每个回合都会往你牌库里白塞一张，几个回合下来牌库就废了。
    ///
    /// ⚠️ 两个游戏版本签名不同：0.107 是 <c>CreateDupe()</c>、0.111 是 <c>CreateDupe(Player)</c>。
    /// **本文件（beta 树）是直接写成 0.111 形态的那一份**，所以这里没有 <c>#if BETA</c>；
    /// 主树那份用 <c>#if BETA</c> 二分，两边行为一致。
    /// 这个转发**刻意放在本文件里**——BardCard.cs 本来就是"版本差异文件"三件套之一
    /// （另两个是 Album.cs 与 Harmonics.cs），差异收在这里，别的卡牌/能力文件才能
    /// 两棵树逐字节相同（合并时的硬要求）。
    /// </summary>
    public static CardModel MakeDupe(CardModel card, Player owner)
    {
        return card.CreateDupe(owner);
    }
}
