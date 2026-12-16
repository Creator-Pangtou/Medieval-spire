using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace StS2Mod.ThiefCode.Cards;

/// <summary>
/// 巧手（Sleight of Hand）——罕见技能：抽 2（3）张牌并**把它们升级**；
/// **被这一次升级上去的牌**在打出前耗能 -1。
///
/// ## 拿"本次抽到的牌"
/// 用 `CardPileCmd.Draw` 的**返回值** —— 它的契约就是"从抽牌堆顶移进手牌的那几张"
/// （主树 `BardCode/Cards/Pluck.cs` 的类注释里有完整论证：**别用"抽牌前后的手牌差集"**，
/// 那会把连锁抽出的牌、被效果拉回手的牌一起算进来）。
///
/// ## 减费为什么用 AddUntilPlayed
/// "直到打出前 -N"正是引擎的原生语义（`CardEnergyCost.AddUntilPlayed`，过期点 = `WhenPlayed`，
/// 打完自动清）。vanilla 的同类写法参考故障机器人的**火箭飞拳**（`RocketPunch`：`EnergyCost.SetUntilPlayed(0)`）
/// 与附魔「沉睡精华」（"在手牌中则费用 -1 直到打出"）。
/// `reduceOnly: true` 是**必须的**：卡面写的是"减少"，不加这个标志会把已经被别的效果降到 0 的牌又抬回来
/// （`LocalCostModifier.IsReduceOnly`）。
///
/// ⚠️ `Add*` 系列**不会**自动刷新卡面显示，所以改完要自己 `InvokeEnergyCostChanged()` ——
/// 这几张牌是刚抽进手的，卡面节点已经建好，不刷新就会显示旧费用。
///
/// ## 只有"抽到时本来就是升级版"的才减费（纠正后的口径）
/// 设计稿写的「其中已升级的牌」= **抽到手时已经带 + 的那些**；被巧手这一次新升级上去的**不减费**。
/// 所以判据必须在 `CardCmd.Upgrade` **之前**取（升完就分不出来了）——
/// 这正是我第一版写反的地方：当时把折扣给了"这次刚升上去的"，与设计稿相反。
/// </summary>
public sealed class SleightOfHand : ThiefCard
{
    public SleightOfHand()
        : base(1, CardType.Skill, CardRarity.Uncommon, TargetType.Self)
    {
    }

    /// <summary>抽牌张数（基础 2，升级 3）——设计稿的 `抽2（3）`。</summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CardsVar(2),
        //只为描述服务：卡面里的 {Energy:energyIcons()} 必须挂在一个**类型为 EnergyVar** 的
        //"Energy" 变量上才能渲染成能量图标（EnergyIconsFormatter 会检查类型，普通 DynamicVar 不行）。
        //值就是本牌每次减的费用 1（照主树 GrandFinale / Modulation 的写法）。
        new EnergyVar(1)
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        //先快照成 List 再遍历，别抱着实时视图改牌堆。
        List<CardModel> drawn = [.. await CardPileCmd.Draw(choiceContext, DynamicVars.Cards.BaseValue, Owner)];

        foreach (CardModel card in drawn)
        {
            //抽到的牌可能被连锁效果当场移走（主模组有"抽到即自动打出"的乐曲牌）→ 重查牌堆。
            if (card.Pile?.Type != PileType.Hand) continue;

            //X 费牌与不可打出的牌不参与减费（对它们写费用修饰符没有意义）。
            if (card.EnergyCost.CostsX || card.EnergyCost.Canonical < 0) continue;

            //⚠️ 判据必须在**升级之前**取：巧手会把抽到的牌全升一遍，升完就分不出"原本就带 + 的"
            //和"被这次升上去的"了。设计稿的「其中已升级的牌」指的是**抽到时已经带 + 的那些**。
            bool wasUpgraded = card.IsUpgraded;
            if (card.IsUpgradable) CardCmd.Upgrade(card, CardPreviewStyle.None);

            //只有抽到时**本来就是升级版**的才减费；被这次升级上去的不减。
            if (!wasUpgraded) continue;

            card.EnergyCost.AddUntilPlayed(-1, reduceOnly: true);
            card.InvokeEnergyCostChanged();
        }
    }

    /// <summary>升级：抽 2 → 抽 3（设计稿的 `（3）`）。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Cards.UpgradeValueBy(1);
    }
}
