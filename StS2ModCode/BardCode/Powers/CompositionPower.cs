using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.BardCode.Keywords;

namespace StS2Mod.BardCode.Powers;

/// <summary>
/// 创作（Composition）：给接下来打出的 Amount 张牌贴上「乐曲」。
///
/// **贴乐曲必须在 <see cref="BeforeCardPlayed"/>，不能放到 AfterCardPlayed**：
/// 像「专辑」那种牌是在**自己的 OnPlay 里**就算伤害的（数场上有多少张乐曲牌），
/// 到 AfterCardPlayed 才贴就晚了——它会漏算自己，卡面和实际都少 4（6）。
/// 而 BeforeCardPlayed 早于 OnPlay，正好赶得上。
///
/// **扣层数只能在 <see cref="AfterCardPlayed"/>**：改 power 层数要通过
/// <c>PowerCmd.ModifyAmount</c>，而它需要一个 <c>PlayerChoiceContext</c>——
/// BeforeCardPlayed 的签名里没有（只有 CardPlay）。所以拆成两步：
/// 前者负责贴、记下"这次真的贴了"；后者按记录扣。
///
/// ⚠️ 由此带来一个坑：贴上本 power 的那次打出**就是「创作」自己**，
/// 而它的 AfterCardPlayed 会紧接着触发，会把刚上的充能当场吃掉、还把乐曲贴给「创作」。
/// 所以「创作」在施加之后会调一次 <see cref="ArmSkipOwnPlay"/>，让本 power 跳过那一次。
/// （PowerModel 只记 Applier 是哪个**生物**、不记来源牌，所以没法靠比对来源来跳过。）
///
/// 自动打出（乐曲）**同样会消耗充能**——这是作者确认过的字面语义：
/// 只要"打出"就算，不分是不是玩家主动打的。
/// </summary>
public sealed class CompositionPower : BardPower
{
    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    /// <summary>跳过下一次 AfterCardPlayed——由「创作」在贴完自己之后调用。</summary>
    private bool _skipNextAfterCardPlayed;

    /// <summary>本次打出真的贴过乐曲的那张牌（AfterCardPlayed 按它决定要不要扣层数）。</summary>
    private CardModel? _grantedTo;

    /// <summary>让本 power 忽略紧接着的那一次 AfterCardPlayed（即「创作」自己的那次）。</summary>
    public void ArmSkipOwnPlay() => _skipNextAfterCardPlayed = true;

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        _grantedTo = null;

        if (_skipNextAfterCardPlayed) return Task.CompletedTask;
        if (cardPlay?.Card is not { } card) return Task.CompletedTask;
        if (Amount <= 0) return Task.CompletedTask;
        if (Owner.Player is not { } player || card.Owner != player) return Task.CompletedTask;

        //贴上「乐曲」。已经拥有的话是空操作（关键词是集合），但**照样消耗充能**——
        //它就是"你打出的下一张牌"，和本体"下一张攻击牌费用为 0"被浪费掉是同一套处理。
        card.AddKeyword(BardKeywords.Melody);
        _grantedTo = card;
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (_skipNextAfterCardPlayed)
        {
            _skipNextAfterCardPlayed = false;
            return;
        }

        if (_grantedTo is null || cardPlay?.Card != _grantedTo) return;
        _grantedTo = null;

        await PowerCmd.ModifyAmount(choiceContext, this, -1, null, null);

        if (Amount <= 0)
        {
            await PowerCmd.Remove(this);
        }
    }
}
