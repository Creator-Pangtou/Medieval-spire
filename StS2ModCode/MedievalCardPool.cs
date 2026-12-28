using System;
using System.Collections.Generic;
using System.Linq;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Unlocks;

namespace StS2Mod;

/// <summary>统一角色池的候选顺序，让联机各端的同一随机下标指向同一张牌。</summary>
public abstract class MedievalCardPool : CustomCardPoolModel
{
    // 仅用于生成候选，不改变战斗牌堆的顺序、重复数或随机流。
    internal static IEnumerable<T> InStableOrder<T>(IEnumerable<T> cards) where T : CardModel =>
        cards.OrderBy(card => card.Id.Entry, StringComparer.Ordinal);

    protected override IEnumerable<CardModel> FilterThroughEpochs(UnlockState unlockState, IEnumerable<CardModel> cards) =>
        InStableOrder(base.FilterThroughEpochs(unlockState, cards));
}
