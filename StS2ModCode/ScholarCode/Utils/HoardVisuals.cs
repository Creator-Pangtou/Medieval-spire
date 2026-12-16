using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>
/// 守藏效果触发时的**白光提示**（2026-11-29 作者要求；同日加强过一次，作者反馈原白闪太弱）：
/// 触发的那张牌若在本方手牌里，就——
///   · 卡面**高亮描边**染成纯白并播本体 `NCardHighlight.AnimFlash()`（描边加粗到 0.15 再回落，
///     也就是本体"开始瞄准出牌"那一下的闪光）；
///   · 卡面上方的 Flash 光晕再闪一发（纯白）。
/// 同一张牌被连续触发多次时**逐次排队闪**，不会因为 tween 被重启而看起来只闪了一次
/// （擦亮+ 可能两次抽到同一张牌）；全部闪完后调 `holder.UpdateCard()` 把描边恢复成
/// 本体状态（可打出青 / 金光 / 红光 / 隐藏）。
///
/// 调用点（保证「被动被保留」与「主动触发」都会闪、每张牌每次触发只闪一次）：
///   · <see cref="Cards.ScholarCard.BeforeFlush"/> —— 回合末被保留的被动触发；
///   · <see cref="HoardEffects.TriggerAsync"/> —— 擦亮 / 保养藏书等主动触发；
///   · <see cref="Powers.CareHoardPower"/> —— 非学者牌上「呵护」标记的被动触发。
///
/// 只影响本地界面：拿不到手牌节点（别家手牌 / 牌已在别处）时静默跳过。
/// </summary>
internal static class HoardVisuals
{
    /// <summary>单次提示的总时长（与本体 AnimFlash 的两段 tween 对齐：0.1 + 0.35）。</summary>
    private const float FlashDurationSeconds = 0.45f;

    /// <summary>每个手牌 holder 的排队状态（holder 被回收后自动释放）。</summary>
    private sealed class FlashState
    {
        public int Pending;
        public bool Playing;
    }

    private static readonly ConditionalWeakTable<NHandCardHolder, FlashState> States = new();

    /// <summary>让这张牌（若在本方手牌里）闪一下白光；正在闪时排到后面再闪。</summary>
    public static void FlashWhite(CardModel card)
    {
        if (NCombatRoom.Instance?.Ui.Hand is not { } hand) return;
        if (hand.GetCardHolder(card) is not NHandCardHolder holder) return;

        FlashState state = States.GetOrCreateValue(holder);
        state.Pending++;
        if (!state.Playing)
        {
            PlayNext(holder, state);
        }
    }

    private static void PlayNext(NHandCardHolder holder, FlashState state)
    {
        if (!GodotObject.IsInstanceValid(holder))
        {
            state.Pending = 0;
            state.Playing = false;
            return;
        }

        state.Pending--;
        state.Playing = true;

        // 1) 高亮描边：纯白 + 加粗闪光（本体瞄准出牌那一下的 AnimFlash）。
        if (holder.CardNode is { CardHighlight: { } highlight })
        {
            highlight.Modulate = new Color(1f, 1f, 1f, 1f);
            highlight.AnimFlash();
        }

        // 2) 卡面上的光晕：纯白、比本体默认的 0.6 更亮，同时作为排队计时器。
        Control? flash = holder.GetNodeOrNull<Control>("Flash");

        Tween tween = holder.CreateTween();
        if (flash is not null)
        {
            flash.Scale = Vector2.One;
            flash.Modulate = new Color(1f, 1f, 1f, 1f);
            tween.TweenProperty(flash, "modulate:a", 0.85f, 0.12f);
            tween.TweenProperty(flash, "modulate:a", 0f, FlashDurationSeconds - 0.12f);
        }
        else
        {
            tween.TweenInterval(FlashDurationSeconds);
        }

        tween.Finished += () =>
        {
            if (!GodotObject.IsInstanceValid(holder))
            {
                state.Pending = 0;
                state.Playing = false;
                return;
            }

            if (state.Pending > 0)
            {
                PlayNext(holder, state);
                return;
            }

            state.Playing = false;
            // 白闪把描边改白并留在"显示"宽度，这里让本体重算一遍恢复原状态。
            holder.UpdateCard();
        };
    }
}
