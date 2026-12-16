using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ThiefCode.Modifiers;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 殒命暗影（Fated Shadow）—— 稀有技能：0 费，**这张牌始终是你打出的上一张牌的复制**。
/// 升级后获得**保留**（设计稿的 `（保留）`）。
///
/// ## 机制：变身 + "本质"挂件
/// "成为上一张牌的复制"用 <see cref="CardCmd.Transform"/> 做 —— 复制牌来自
/// `card.CreateClone()`（"上一张打出的牌"的取法照本体遗物 `HistoryCourse`：
/// `History.CardPlaysFinished.LastOrDefault(…!IsDupe)?.CardPlay.Card` ✓）。
/// ⚠️ 用 `CreateClone()` 而**不是** `CreateDupe()`：dupe 会被引擎判成"打完即离场"
/// （`GetResultPileTypeForCardPlay` 里 `if (IsDupe) return PileType.None`），而且 `CreateDupe`
/// 会**剥掉「消耗」关键词** —— 我们要的是"像真牌一样进弃牌堆/消耗堆"，所以取底层那支。
///
/// ⚠️ **难点是"这张牌会一直变化"**：`CardCmd.Transform` 变出来的是**全新卡**，
/// 原卡身上挂的任何东西（关键词、附魔、BaseLib 的 `CardModifier`）**都不会跟过去**。
/// 所以"本质"必须由**每次变完立刻重新挂上去**的 <see cref="FatedShadowEssence"/> 承载：
///  · 本卡自己（还是原形态时）→ 由本类的 `AfterCardPlayed` 负责变身；
///  · 变过身之后（现在是别人牌的复制）→ 由挂件上的同一个 `AfterCardPlayed` 负责再变。
/// 两者共用 <see cref="MimicAsync"/>，所以口径只有一份。
///
/// ## ⚠️ "变身后洗白"是**刻意的设计**（2026-10-06 作者裁定），别当成 bug 去"修"
/// 变身会换一张全新卡，所以**除「保留」外，一切贴在当前复制体上的东西都会随变身消失**：
///  · 万能钥匙贴的**重放**（`BaseReplayCount`）→ 丢；
///  · 软底鞋 / 爪钩贴的**挂件**（`CardModifier`）→ 丢；
///  · 别的来源加的**关键词** → 丢。
/// **唯一的例外是「保留」**：升级过的本卡带保留，变身后由挂件 `Amount` 记住并重新
/// `ApplyKeyword(Retain)`（设计稿原话："升级后获得保留，则变化以后也获得保留"）。
/// 我把"要不要保住保留"存在挂件 `Amount` 里（1 = 要），因为变完身那张牌已经不是本卡、问不出"原本升级没有"。
/// 想改成"什么都跟着走"，要动三处：关键词增量（`Keywords − CanonicalKeywords`）、
/// 挂件快照（`Modifiers(card)` + `MutableClone()` 重挂）、以及 `BaseReplayCount` 抄一份。
///
/// ## 另两条引擎固有行为（作者确认符合预期）
///  · 复制的是**能力牌** → 打出后**离场**（既不进弃牌堆也不进消耗堆）——
///    这是 `GetResultPileTypeForCardPlay` 里 `Type == CardType.Power → PileType.None` 定的，
///    **所有**能力牌都这样，与是不是复制品无关；
///  · 复制的是**带「消耗」的牌** → 打出后进**消耗堆**（`CreateClone` 不剥消耗，见上）。
///
/// ## 边界：**任何战斗牌堆都能变，但绝不碰牌组原牌**
/// 2026-10-06 用户实测反馈"进弃牌堆以后就不跟着变了" —— 原实现只认 `PileType.Hand`，
/// 于是牌一进弃牌堆（或抽牌堆）就停止跟踪，抽回来时还是上一轮的旧复制。**现在放开到所有战斗牌堆**：
/// 手牌 / 抽牌堆 / 弃牌堆都会跟着"上一张打出的牌"更新（所以抽回来时它已经是最新的复制）。
///
/// 四条仍然要挡：
///  · **非战斗牌堆**（`!CardPile.IsCombatPile`）—— 主要是 `PileType.Deck`：牌组的**原牌**也是本卡模型的
///    实例、也可能被遍历到，改了它就是**永久改牌组**（本工程的老坑，见 [[sts2mod-combat-start-choice]]）；
///  · **消耗堆**：这场战斗不会再回来，变了也没人看得见；
///  · **自己被打出的那一次**（`cardPlay.Card == self`，见下面 MimicAsync 的首行守卫）——
///    出牌途中变身会把"归位"整段跳过（原因见 <see cref="ThiefSidestep"/> 的类注释）；
///  · **`PileType.Play` 里的牌**（2026-10-12 加，玩家报"一整局浮在屏幕中间的牌"）——
///    与上一条同源但更彻底：Play 堆是"出牌途中的临时居所"，对那里的牌做 `CardCmd.Transform`
///    会让替换牌被搁在 Play 堆里再没人管（**不报错、不卡死，就是永久浮在出牌位**）。
///    药水/自动打出/重放这类套娃出牌会造出"`self` 不是 `cardPlay.Card`、但 `self` 仍在 Play 堆里"的窗口。
///
/// ## "上一张打出的牌"的口径
/// 照 `HistoryCourse`：`CardPlaysFinished` 里**最后一条自己的、且不是复制牌（`!IsDupe`）**的记录。
/// 排除复制牌是刻意的：本卡变身之后自己就是一张复制牌，打出去会记进历史，
/// 不排除的话下次会"复制上一次的复制"。
///
/// ## 已知边界
///  · 战斗里打出的**第一张牌**之前没有任何历史 → 本卡保持原样，打出去什么都不做（设计稿未定义，取"不变身"）；
///  · 打出的是"已经是同一张牌的复制"时不重复变身（省一次无谓的重建）。
/// </summary>
public sealed class FatedShadow : ThiefCard
{
    /// <summary>
    /// 悬停提示：「殒命暗影：这张牌始终是你打出的上一张牌的复制」。
    ///
    /// **原形态与变身之后都要挂**：原形态走本卡的 `ExtraHoverTips`，
    /// 变身之后走 <see cref="FatedShadowEssence.AddTips"/>（挂件跟着卡走）——
    /// 否则玩家看到一张"别的牌的复制"根本猜不到它还能继续变。
    ///
    /// ## ⚠️ 这张表的键**不带 `STS2MOD-` 前缀**（与 cards / powers 那套相反）
    /// BaseLib 给模型 id 加前缀的补丁条件写的是 `type.IsAssignableTo(typeof(ICustomModel))`，
    /// 而 `CardModifier : AbstractModel, IComparable<CardModifier>` —— **它不实现 `ICustomModel`**，
    /// 所以它的 `Id.Entry` 是**裸 slug**（`FATED_SHADOW_ESSENCE`），`GetLoc()` 拼出来的键也是裸的。
    /// 照卡表的习惯写带前缀的键，运行时**找不到 → 卡面直接印出键名**
    /// （2026-10-06 实机症状：描述下面多一行 `card_modifiers.FATED_SHADOW_ESSENCE.description`）。
    ///
    /// 另外这张自建表还要在 `MainFile` 里 `CustomLocTableManager.Register("card_modifiers")`
    /// 才会被引擎加载（BaseLib 只自动收集"模型类别"对应的表）。
    /// </summary>
    public static IHoverTip EssenceTip => new HoverTip(
        new LocString("card_modifiers", "FATED_SHADOW_ESSENCE.title"),
        new LocString("card_modifiers", "FATED_SHADOW_ESSENCE.hover"));

    /// <summary>鼠标移到本卡（原形态）上时显示那条说明。</summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [EssenceTip];

    public FatedShadow()
        : base(0, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    /// <summary>升级：获得保留（设计稿的 `（保留）`）。</summary>
    protected override void OnUpgrade()
    {
        AddKeyword(CardKeyword.Retain);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        => await MimicAsync(choiceContext, this, cardPlay);

    /// <summary>
    /// 本卡与它的"本质"挂件共用的变身逻辑（口径只有这一份）。
    /// ⚠️ 早退顺序讲究：**先**挡掉"自己被打出"（否则一变身就会把自己从 hook 体系里摘掉）、
    /// 再挡"不在手牌里"，最后才去查历史。
    /// </summary>
    public static async Task MimicAsync(PlayerChoiceContext choiceContext, CardModel self, CardPlay? cardPlay)
    {
        if (cardPlay?.Card is null) return;
        if (cardPlay.Card == self) return;                                  // 自己被打出 → 不管

        //⚠️ 边界见类注释：**任何战斗牌堆**（手牌/抽牌堆/弃牌堆）都跟着变，
        //   但绝不碰非战斗牌堆（牌组原牌改了就是永久的）、消耗堆、以及 **Play 堆**。
        if (self.Pile is not { } pile) return;
        if (!pile.IsCombatPile) return;
        if (pile.Type == PileType.Exhaust) return;

        //⚠️⚠️ **正在打出的牌（住在 Play 堆里）绝对不能变** —— 2026-10-12 玩家报"有张牌一整局浮在屏幕中间"：
        //   Play 是"出牌途中的临时居所"，出牌流程收尾的"归位"要求 `pile != null && pile.Type == Play`；
        //   而 `CardCmd.Transform` 会把原牌从堆里摘掉（Pile → null）→ **归位那一段整段被跳过** →
        //   替换牌被放进 Play 堆之后再没有任何代码会去挪它 → 那张卡就永远浮在出牌位。
        //   不抛异常、也不卡死，所以日志里什么都看不到（详见 ThiefSidestep 的类注释，它讲的是同一个坑）。
        //   常规路径已经被上面那句 `cardPlay.Card == self` 挡住了，这里是**兜底**：
        //   药水/自动打出/重放这类"套娃出牌"会造出 `self` 与 `cardPlay.Card` 不一致、
        //   但 `self` 仍停在 Play 堆里的窗口。
        if (pile.Type == PileType.Play) return;

        if (self.Owner is not { } owner) return;
        if (cardPlay.Card.Owner != owner) return;                           // 只跟"自己"打出的牌
        if (owner.Creature.CombatState is null) return;

        //上一张打出的牌（排除复制牌，见类注释）。
        CardModel? previous = CombatManager.Instance.History.CardPlaysFinished
            .Where(entry => entry.CardPlay.Card.Owner == owner && !entry.CardPlay.Card.IsDupe)
            .Select(entry => entry.CardPlay.Card)
            .LastOrDefault();

        if (previous is null) return;

        //已经和它一模一样（同名同升级状态）→ 不折腾（但挂件仍在，下一张牌照旧跟踪）。
        if (previous.Id == self.Id && previous.IsUpgraded == self.IsUpgraded) return;

        //变身之前先问清楚"要不要保住保留"——变完身这张牌就不是本卡了，问不出来。
        bool keepRetain = self.Keywords.Contains(CardKeyword.Retain);

        //⚠️ 用 `CreateClone()` 而**不是** `CreateDupe()`：
        //   引擎的 `CardModel.GetResultPileTypeForCardPlay` 里写着
        //   `if (IsDupe || Type == CardType.Power) return PileType.None;` ——
        //   **复制牌打完是"离场"**（既不进弃牌堆也不进消耗堆），那是给本体遗物
        //   `HistoryCourse` 那种"立刻自动打出"的临时复制用的语义。
        //   我们这张要躺在手里当替身、打出去要正常进弃牌堆/消耗堆，所以取它的**底层**
        //   `CreateClone()`（与 CreateDupe 只差"不标 IsDupe"，而且没有版本差异）。
        CardModel dupe = previous.CreateClone();

        //CardPreviewStyle.None：变身发生在别人出牌的结算途中，别弹变换预览窗打断节奏。
        await CardCmd.Transform(self, dupe, CardPreviewStyle.None);

        //"本质"要跟着走到新卡上（Transform 不继承任何挂件，见类注释）。
        CardModifier.AddModifier<FatedShadowEssence>(dupe, keepRetain ? 1 : 0);

        //设计稿：升级后获得保留，则变化以后也获得保留。
        if (keepRetain) CardCmd.ApplyKeyword(dupe, CardKeyword.Retain);
    }
}
