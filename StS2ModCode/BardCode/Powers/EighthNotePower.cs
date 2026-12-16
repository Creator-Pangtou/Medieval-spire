using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 八分音符（Eighth Note）：每打出 8 张牌，获得 1 点能量。
///
/// 计数显示照本体两张同款的牌：储君的「环绕轨道」（<c>OrbitPower</c>，图标显示"还差几点能量"）
/// 与无色牌「自动化」（<c>AutomationPower</c>，图标显示"还差几张牌"）。四件事一起抄：
///  · <c>DisplayAmount</c> 覆写成**倒计时**（这里是还差几张），而不是层数——玩家关心的
///    是"还有多久触发"，不是"已经打了几张"；
///  · 计数每次变化都要 <c>InvokeDisplayAmountChanged()</c>，否则图标上的数字不会刷新；
///  · 内部计数放进 <c>InitInternalData()</c> 给的 <c>Data</c> 容器、用 <c>GetInternalData&lt;Data&gt;()</c> 取
///    （本体的标准写法；Publicizer 会把私有嵌套类型也暴露出来）；
///  · <c>PowerInstanceType.Instanced</c>——打第二张八分音符应当**再挂一个从 8 开始倒计时的新图标**，
///    而不是把原来那个加到 16（本体炸弹 Bom 就是这个语义，注释里举的例子就是它）。
///
/// 只数自己打的牌；**复制品（IsDupe）不计**——那些是「卡农」之类的重放，
/// 数进去会让倒计时莫名其妙地跳。
///
/// 计数**跨回合累积**（设计稿写的是"每打出 8 张牌"，没提每回合重置）。
/// </summary>
public sealed class EighthNotePower : BardPower
{
    /// <summary>每多少张牌触发一次（固定 8）。</summary>
    private const int _cardsPerEnergy = 8;

    /// <summary>描述里那个"8"的 DynamicVar 键（照 AutomatioPower 的 BaseCards）。</summary>
    private const string _baseCardsKey = "BaseCards";

    /// <summary>随实例走的内部计数（本体同款：InitInternalData + GetInternalData）。</summary>
    private class Data
    {
        /// <summary>还差几张触发。初值就是满值——Instanced 语义下每个实例各自从头开始数。</summary>
        public int cardsLeft = _cardsPerEnergy;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>打第二张就再挂一个独立倒计时的实例，不叠到同一个上。</summary>
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    /// <summary>图标上显示**还差几张**（不是层数）。</summary>
    public override int DisplayAmount => GetInternalData<Data>().cardsLeft;

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar(_baseCardsKey, _cardsPerEnergy)
    ];

    protected override object InitInternalData() => new Data();

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner != Owner.Player) return;
        if (cardPlay.Card.IsDupe) return;

        Data data = GetInternalData<Data>();
        data.cardsLeft--;
        InvokeDisplayAmountChanged();

        if (data.cardsLeft > 0) return;
        if (Owner.Player is not { } owner) return;

        Flash();
        await PlayerCmd.GainEnergy(Amount, owner);

        data.cardsLeft = _cardsPerEnergy;
        InvokeDisplayAmountChanged();
    }
}
