using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace StS2Mod.ScholarCode.Powers;

/// <summary>
/// 坚持不懈：**每打出 4 张已升级的牌，抽 1 张牌**。
///
/// 形制照本体「环绕轨道」<c>OrbitPower</c>：
///   · `PowerInstanceType.Instanced` —— **每张坚持不懈各自独立计数**（打 2 张就两个倒计数）；
///   · 内部 Data 记已打出的已升级牌数，`DisplayAmount = 4 − 计数 % 4` 在 buff 栏显示倒计数；
///   · 每次 `AfterCardPlayed`（只认自己的牌、`IsFirstInSeries`，防止重放段重复计数）
///     自增；满 4 的整数倍时抽 1 张。
/// </summary>
public sealed class PerseverancePower : ScholarPower
{
    private const int PlaysPerDraw = 4;

    private sealed class Data
    {
        public int upgradedPlayed;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;

    public override int DisplayAmount
        => PlaysPerDraw - GetInternalData<Data>().upgradedPlayed % PlaysPerDraw;

    protected override object InitInternalData() => new Data();

    public override async Task AfterCardPlayed(
        PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner.Creature != Owner) return;
        if (!cardPlay.Card.IsUpgraded) return;
        if (!cardPlay.IsFirstInSeries) return;
        if (Owner.IsDead || Owner.CombatState is null || Owner.Player is null) return;

        Data data = GetInternalData<Data>();
        data.upgradedPlayed += 1;

        if (data.upgradedPlayed % PlaysPerDraw == 0)
        {
            Flash();
            await CardPileCmd.Draw(choiceContext, 1, Owner.Player);
        }

        InvokeDisplayAmountChanged();
    }
}
