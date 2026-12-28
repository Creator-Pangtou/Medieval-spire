using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using StS2Mod.ThiefCode.Keywords;
using StS2Mod.StS2ModCode;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 盗贼的**小工具 token** 基类 —— 与「小刀」（本体 <c>Shiv</c>）同类：**无色**的衍生牌，
/// 由别的牌临时造出来（袖箭由暗藏危机、烟雾弹由遁逃、六种由一应俱全、随机一种由备用工具）。
///
/// ## 「档次」与「稀有度」是**两回事**（2026-10-06 定稿）
/// 工具在**引擎眼里永远是 `CardRarity.Token`**，设计稿写的普通/罕见/稀有只存在本类的
/// <see cref="ToolRarity"/> 里，用在两处：
///  1. **卡名横幅的颜色** —— `CustomBannerMaterialPath`（BaseLib 的前缀补丁，
///     非 null 就顶掉 `CardModel.BannerMaterialPath`）。**这一步不能靠改 `Rarity` 来做**：
///     百科的「衍生牌」栏是按 `Rarity` 筛的（`NCardLibrary._rarityFilters`），
///     把稀有度改成真实的普通/罕见/稀有之后，工具就从「衍生牌」里消失、散进了那三栏
///     （用户实测发现，2026-10-06）；
///  2. **随机工具的权重**（见 `RarityWeights`）。
///
/// ⚠️ 所以 `Rarity` 在工具上**恒为 Token**，任何"按稀有度取工具"的代码都要读
/// <see cref="ToolRarity"/> 而不是 `Rarity`（一应俱全/应有尽有/权重表都是这么写的）。
///
/// ## 池归到本体的 `TokenCardPool`（这是关键决定）
/// 设计稿写的是"工具属于**无色牌**"，所以它们**不能**挂盗贼自己的池。挂 `TokenCardPool` 一举满足三条：
///  1. **属于"非黑色"**（= 非盗贼卡池）—— <see cref="Powers.FinessePower.IsMyNonBlackCard"/> 的
///     `card is not ThiefCard` 判据天然成立（本类不继承 <see cref="ThiefCard"/>，别改成继承它）；
///  2. **不属于"其他颜色"**（= 非盗贼卡池**且不含无色**）—— "其他颜色"的候选一律取自
///     `UnlockState.CharacterCardPools`（只有角色池），`TokenCardPool` 不在其中，
///     所以随机应变/顺手牵羊/一掷千金永远抽不到工具，与设计稿口径一致；
///  3. **不会漏进随机生成**—— 本体的随机造牌只用角色池与 `ColorlessCardPool`（技能药水那条路），
///     `TokenCardPool` 除了 token 自己没有任何生成入口。`ColorlessCardPool` 才是"无色奖励池"，
///     工具**刻意不挂它**（挂上去就会被药水/无色奖励开出来）。
///
/// ## token 纪律
///  · **进图鉴**（2026-10-06 用户改）：本类**不传** `showInCardLibrary`，用基类默认的 `true`
///    —— 九件工具会出现在百科的「衍生牌」栏里，和本体的小刀/灵魂同区（`TokenCardPool`）。
///    列表只认这一个判据（`NCardLibraryGrid._Ready` 里 `if (card.ShouldShowInCardLibrary)`），
///    而"点亮到能点开看描述"那一步由本模组的 `UnlockModCardsPatch` 负责
///    （它原来按 `CardRarity.Token` 跳过隐藏 token，现在**不再跳过**，因为工具就是要被点亮的）；
///  · **必须覆写 `CanBeGeneratedInCombat => false`** —— 战斗内"随机生成一张牌"的过滤器
///    （`CardFactory.FilterForCombat`）条件是 `CanBeGeneratedInCombat && Rarity ∉ {Basic, Ancient, Event}`；
///    `Token` 稀有度**不在排除之列**（见 [[sts2mod-card-generation-filter]]），所以这条覆写是唯一的闸，绝不能删；
///  · 本地化仍需中英各 2 条 key，且 **`工具` 是自定义关键词、不会自动追加到卡面描述**，
///    要逐卡手写在描述最前面。
///
/// ## 卡面样式
/// `TokenCardPool` 的 `CardFrameMaterialPath` 是 `card_frame_colorless`、能量色名是 `colorless`
/// —— 所以工具自动是无色卡框 + 无色能量图标；**卡名横幅的颜色由 `CustomBannerMaterialPath` 单独给**。
/// </summary>
[Pool(typeof(TokenCardPool))]
public abstract class ThiefTool(int cost, CardType type, CardRarity toolRarity, TargetType target) :
    ThiefCardBase(cost, type, CardRarity.Token, target)
{
    /// <summary>
    /// 工具的**档次**（设计稿的 普通 / 罕见 / 稀有）—— 与引擎眼里的 `Rarity`（恒为 Token）分开。
    /// 只用于两处：卡名横幅颜色（<see cref="CustomBannerMaterialPath"/>）与随机权重。
    /// </summary>
    public CardRarity ToolRarity { get; } = toolRarity;

    /// <summary>
    /// 卡名横幅材质：按 <see cref="ToolRarity"/> 取**本体那几张材质**（与真实稀有度卡用的同一批），
    /// 于是"罕见工具长得像罕见卡"。
    ///
    /// 三个路径直接抄 `CardModel.BannerMaterialPath` 那张 switch 里的原值（见 BaseLib
    /// `CustomBannerMaterialPath` 的注释："See CardModel.BannerMaterialPath for basegame material paths"）。
    /// ⚠️ 返回 null 就会退回按 `Rarity` 取（Token → 普通材质），所以这里**必须返回值**。
    /// </summary>
    public override string? CustomBannerMaterialPath => ToolRarity switch
    {
        CardRarity.Uncommon => "res://materials/cards/banners/card_banner_uncommon_mat.tres",
        CardRarity.Rare => "res://materials/cards/banners/card_banner_rare_mat.tres",
        _ => "res://materials/cards/banners/card_banner_common_mat.tres",
    };
    /// <summary>
    /// 「工具」关键词。它同时是**一应俱全的枚举判据**（"将每种工具放入手牌"），
    /// 所以新做的工具只要挂上基类这个关键词就自动被一应俱全收进去，不用改那张牌。
    /// </summary>
    public override IEnumerable<CardKeyword> CanonicalKeywords => [ThiefKeywords.Tool];

    /// <summary>
    /// 战斗内随机造牌必须关掉（见类注释第二条纪律）。
    /// ⚠️ 不影响正常生成路径：`CardPileCmd.AddGeneratedCardToCombat` / `CombatState.CreateCard&lt;T&gt;`
    /// 是直造，不经过任何过滤器 —— 所以袖箭/烟雾弹照样能被打出来。
    /// </summary>
    public override bool CanBeGeneratedInCombat => false;

    /// <summary>
    /// 造 <paramref name="count"/> 张指定的工具塞进手牌 —— 照抄本体 <c>Shiv.CreateInHand</c>
    /// （小刀就是这么被"刀刃之舞"发到手里的）。三处细节都是本体写好的：
    ///  1. `count &lt;= 0` 与**战斗已结束**时直接返回空数组（`CombatManager.Instance.IsOverOrEnding`），
    ///     "结束了还往手牌塞牌"会让结算流程拿到脏数据；
    ///  2. 用 `combatState.CreateCard&lt;T&gt;(owner)` 直造 —— **不走任何随机生成过滤器**，
    ///     所以工具自己 `CanBeGeneratedInCombat =&gt; false` 不会妨碍它们被正常发出来；
    ///  3. 用复数版 `AddGeneratedCardsToCombat` 一次加完（每张各自触发一次"进入战斗"的钩子，
    ///     但只做一次界面更新，比循环调单数版干净）。
    ///
    /// 是 **public**（本体 `Shiv.CreateInHand` 也是 public static）：调用方是
    /// <see cref="SlipAway"/> / <see cref="HiddenDanger"/> 这些**职业牌**，
    /// 它们是 <see cref="ThiefCard"/> 的子类、与本类**不是同一条继承链**，protected 够不着。
    /// </summary>
    public static async Task<IReadOnlyList<CardModel>> CreateToolsInHand<T>(
        Player owner, int count, ICombatState combatState) where T : ThiefTool
    {
        if (count <= 0 || CombatManager.Instance.IsOverOrEnding) return [];

        List<CardModel> tools = [];
        for (int i = 0; i < count; i++)
        {
            tools.Add(combatState.CreateCard<T>(owner));
        }

        await CardPileCmd.AddGeneratedCardsToCombat(tools, PileType.Hand, owner);
        return tools;
    }

    /// <summary>
    /// 「随机一件工具」按稀有度的权重（2026-10-06 用户要求"随机性按照稀有度权重不同"给的）。
    ///
    /// 三个数就是相对权重，不是百分比 —— 现取 **普通 4 / 罕见 2 / 稀有 1**：
    /// 九件工具（每种三件）合计 21 份 → 普通每种 19%、罕见每种 9.5%、稀有每种 4.8%；
    /// 按**稀有度**看则是 57% / 29% / 14%。想调手感只改这三个数即可（分母自动跟着变）。
    /// ⚠️ 改这里**不影响**其它任何取牌路径（随机应变/一掷千金/闪身都只认角色池，抽不到工具）。
    /// </summary>
    private static readonly Dictionary<CardRarity, float> RarityWeights = new()
    {
        [CardRarity.Common] = 4f,
        [CardRarity.Uncommon] = 2f,
        [CardRarity.Rare] = 1f,
    };

    /// <summary>
    /// 工具全表（本体 `TokenCardPool` 里挂「工具」关键词的卡）。
    /// **按 `Id.Entry` 排序**：权重抽取要遍历两遍，顺序必须在两端一致（多人 lockstep），
    /// 靠枚举顺序虽然也稳，但显式排序更不会被"将来谁改了注册顺序"坑到。
    /// </summary>
    public static List<ThiefTool> ToolsInPool() =>
    [
        .. ModelDb.CardPool<TokenCardPool>().AllCards
            .OfType<ThiefTool>()                                  // 「工具」关键词就挂在基类上，所以这里等价于按关键词筛
            .Where(card => card.Keywords.Contains(ThiefKeywords.Tool))
            .OrderBy(card => card.Id.Entry, System.StringComparer.Ordinal)
    ];

    /// <summary>
    /// 按**档次加权**抽一件随机工具的**本体模型**（canonical，不造实例、不进任何牌堆）。
    /// 全模组的"随机工具"都在这里掷骰 —— <see cref="CreateRandomTool"/> 与
    /// <see cref="CreateRandomToolInHand"/> 都从它取，别在别处再写一遍权重。
    ///
    /// ⚠️ <paramref name="rarityFilter"/> 比的是 <see cref="ToolRarity"/>，不是引擎的 `Rarity`。
    ///
    /// 随机走 `RunState.Rng.CombatCardGeneration`（本体的"生成一张牌"那条流，与顺手牵羊同源），
    /// 并用引擎自带的 `Rng.WeightedNextItem`（轮盘法、只消耗一次随机数）——
    /// **别自己写 `TakeRandom` 之后再二次掷骰**，那会多消耗随机数、也容易在多人下走岔。
    /// </summary>
    public static ThiefTool? PickRandomTool(Player owner, CardRarity? rarityFilter = null)
    {
        List<ThiefTool> tools = ToolsInPool();

        //按**档次**收窄（「应有尽有」要的是"一张普通工具"）；收窄后权重表仍然生效
        //（同档次的每件权重相同，等于等概率）。
        if (rarityFilter is { } rarity)
        {
            //⚠️ 比的是 `ToolRarity`（档次）不是 `Rarity` —— 工具在引擎眼里恒为 Token。
            tools = [.. tools.Where(tool => tool.ToolRarity == rarity)];
        }

        if (tools.Count == 0)
        {
            MainFile.Logger.Warn($"[{MainFile.ModId}] 找不到任何工具（「工具」关键词一张都没挂上？），随机工具不生效。");
            return null;
        }

        //权重回调的形参是可空的（`Func<T?, float>`），先挡掉 null 再取权重
        //（取不到稀有度就按"普通"档 1 计，宁可给个中庸值也别返回 0 ——
        // 全 0 会让 `WeightedNextItem` 直接退回列表第一项）。
        return owner.RunState.Rng.CombatCardGeneration
            .WeightedNextItem(tools, tool => tool is null ? 0f : RarityWeights.GetValueOrDefault(tool.ToolRarity, 1f));
    }

    /// <summary>
    /// 造一件随机工具的**实例**（`upgraded` = 已升级），**但不进牌堆** ——
    /// 给"落点不由本方法决定"的调用方用：「利用」把状态/诅咒**变化**成工具，
    /// 落点由 `CardCmd.Transform` 放进原牌原来的牌堆与位置。
    ///
    /// <paramref name="upgraded"/> = true 时造出来的是**已升级的**工具（「神奇背包」升级后走这条）。
    /// 升级发生在**进牌堆之前**，所以 `CardCmd.Upgrade` 是安全的
    /// （它内部的升级预览只在牌位于牌组时才跑，见吟游 Slide/Guqin 的同类注释）。
    /// </summary>
    public static CardModel? CreateRandomTool(
        Player owner, ICombatState combatState, CardRarity? rarityFilter = null, bool upgraded = false)
    {
        if (PickRandomTool(owner, rarityFilter) is not { } canonical) return null;

        CardModel card = combatState.CreateCard(canonical, owner);

        if (upgraded) CardCmd.Upgrade(card, CardPreviewStyle.None);

        return card;
    }

    /// <summary>
    /// 造一件**随机（按档次加权）**工具塞进手牌 —— 「备用工具」（不限档次）、
    /// 「应有尽有」（<paramref name="rarityFilter"/> = 普通档）、「神奇背包」（罕见/稀有各一张）
    /// 与「物尽其用」（按预谋值发若干张）用它。
    ///
    /// 掷骰与造实例分别走 <see cref="PickRandomTool"/> / <see cref="CreateRandomTool"/>（本方法只负责入牌堆）。
    /// </summary>
    public static async Task<CardModel?> CreateRandomToolInHand(
        Player owner, ICombatState combatState, CardRarity? rarityFilter = null, bool upgraded = false)
    {
        if (CombatManager.Instance.IsOverOrEnding) return null;
        if (CreateRandomTool(owner, combatState, rarityFilter, upgraded) is not { } card) return null;

        await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, owner);
        return card;
    }
}
