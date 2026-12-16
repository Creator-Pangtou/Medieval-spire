using System;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Relics;

namespace StS2Mod.ScholarCode.Utils;

/// <summary>只读查询。预览和费用检查不能消耗加成。注册表只存类型与纯函数，不存玩家状态。</summary>
public static class SpellWisdom
{
    private static readonly Dictionary<Type, Func<RelicModel, CardModel, decimal>> Providers = new();

    public static void RegisterRelic(Type type, Func<RelicModel, CardModel, decimal> value)
        => Providers[type] = value;

    public static decimal Total(CardModel card)
    {
        if (card.IsCanonical || card.Owner is not { } player) return 0m;
        var c = player.Creature;
        decimal total = (c.GetPower<WisdomPower>()?.Amount ?? 0)
                      + (c.GetPower<HiddenWisdomPower>()?.Amount ?? 0);
        if (c.CombatState == null || !SpellRules.IsSpell(card)) return total;
        total += c.GetPower<ConcentrationPower>()?.Bonus(card) ?? 0;
        total += c.GetPower<ScriptoriumPower>()?.Bonus(card) ?? 0;
        foreach (var relic in player.Relics)
        {
            if (relic is MagnifyingGlass glass) total += glass.Bonus(card);
            else if (Providers.TryGetValue(relic.GetType(), out var value)) total += value(relic, card);
        }
        return total;
    }
}

/// <summary>每个来源独立持有。首段锁定卡牌，末段释放。嵌套法术不能借用外层加成。</summary>
internal sealed class SpellWindow
{
    private bool _available;
    private CardModel? _target;
    private int _snapshot;

    internal void Reset(bool available)
    {
        _target = null;
        _snapshot = 0;
        _available = available;
    }

    internal int Bonus(CardModel card, int amount) =>
        _target != null ? (card == _target ? _snapshot : 0) : (_available ? amount : 0);

    internal bool Begin(CardPlay play, int amount)
    {
        if (!_available || amount <= 0 || play.PlayIndex != 0 || !SpellRules.IsSpell(play.Card)) return false;
        _available = false;
        _target = play.Card;
        _snapshot = amount;
        return true;
    }

    internal int Finish(CardPlay play)
    {
        if (_target == null || play.Card != _target || play.PlayIndex < play.PlayCount - 1) return 0;
        int spent = _snapshot;
        Reset(false);
        return spent;
    }
}
