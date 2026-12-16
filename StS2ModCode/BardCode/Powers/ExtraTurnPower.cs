using System.Threading.Tasks;
using BaseLib.Utils.Attributes;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 额外回合——「史诗」的落幕效果落在它身上：打出后本回合结束时**立刻再打一个回合**。
///
/// 写法照本体自己的额外回合 power（<c>Models.Powers.Mocks.MockExtraTurnPower</c>，
/// 本体测试用的最小实现，两个版本里都有；0.111 新增的龙涎香 <c>AmbergrisPower</c> 同款结构）：
/// 引擎在回合结束时问每个 power <see cref="ShouldTakeExtraTurn"/>，
/// 点了头就再给你一个回合，回合走完再回来 <see cref="AfterTakingExtraTurn"/> 递减。
///
/// 层数 = 还能多打几个回合：合奏形态下落幕每多触发一次就多来一层，也就多一个回合。
///
/// **图标可见**（2026-09-26 起）：本体那个额外回合 power 是隐藏的（只存在于"本回合结束"到
/// "额外回合结束"之间，玩家从"又轮到我"就能看出来），但本模组有两处**提前**发这层 buff 的来源——
/// 「木马模型」（战斗中掉够血当场发）与「史诗」的落幕——挂着的时候玩家需要看得见
/// "我账上存着一个额外回合"，所以**去掉隐藏、按普通 buff 显示**（层数徽标即还能多打几个回合）。
///
/// 随之而来的两点：
///  · 需要美术与词条：图标路径是 <c>images/powers/extra_turn_power.png</c>
///    （用 <c>python arts/make_power_icon.py arts/额外回合_power.png extra_turn_power</c> 生成）
///    —— 目前**缺图**，游戏里回退显示通用的 <c>power.png</c> 占位；
///    本地化词条 <c>STS2MOD-EXTRA_TURN_POWER.*</c> 早已就位。
///  · 它在回合末尾会短暂闪一下（引擎在那时结算并递减），属预期。
/// </summary>
// ⚠️ 类名必须避开本体同名能力（0.113/0.114 本体新增 Models.Powers.ExtraTurnPower）。
// BaseLib 的 "STS2MOD-" 前缀补丁一旦没生效，类名 Slugify 后就是 entry → 撞本体 →
// DuplicateModelException 直接打断启动。用 [CustomID] 把 id 钉回 STS2MOD-EXTRA_TURN_POWER
// （能力图标路径按 entry 派生、本地化键也按 entry，钉住后两者与老存档都不受影响）。
// ⚠️ 注意 `PowerVar<T>` 的动态变量名取自 `typeof(T).Name`：改名后 SandsOfTime 的
// `{ExtraTurnPower}` 占位符要显式钉住名字（见该文件），否则药水描述里的数字会丢。
[CustomID("STS2MOD-EXTRA_TURN_POWER")]
public sealed class BardExtraTurnPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    //可见性用基类默认值（PowerModel.IsVisibleInternal => true），不再覆写为隐藏。
    //（本体的额外回合 power 是 IsVisibleInternal => false，我们刻意与他不同，理由见类注释。）

    /// <summary>
    /// 层数 &gt; 0 才点头——这一句是照 0.111 龙涎香的 <c>AmbergrisPower</c> 写的
    /// （本体的 <c>MockExtraTurnPower</c> 没写，但那是测试用的一次性实现）。
    /// 保底的意义很大：万一 power 在 0 层时还留在身上，没有这一句引擎会**一直**点头，
    /// 一个回合就再也结束不了了。
    /// </summary>
    public override bool ShouldTakeExtraTurn(Player player)
    {
        return Amount > 0 && player == Owner.Player;
    }

    public override async Task AfterTakingExtraTurn(Player player)
    {
        if (player == Owner.Player)
        {
            await PowerCmd.Decrement(this);
        }
    }
}
