using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace StS2Mod.StS2ModCode.Powers;

/// <summary>
/// 强效药（Potent Potion）：拥有者使用药水时，该药水效果翻倍（参考杀戮尖塔 1 的神圣树皮）。
/// 机制：BeforePotionUsed 钩子在药水 OnUse 之前触发——
///  1. 数值型药水：把各 DynamicVar 的 BaseValue ×2（效果读取 BaseValue 生效）；
///  2. 生成/抽取类效果（如获得随机卡牌）：翻倍由对应药水逻辑读取的计数变量自然覆盖；
///     无法用变量表达的药水（纯触发型）不受影响。
/// 翻倍在使用结束后（AfterPotionUsed）**还原**：防止对同一药水实例反复使用
/// （如石化蟾蜍的"药水形状的石头"可重复使用）时翻倍无限累积（15→30→60→120…）。
/// 每次使用都是"基础值 ×2"，用后还原。
/// </summary>
public sealed class PotentPotionPower : StS2Power
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;

    /// <summary>本次使用中被翻倍的药水及其翻倍前的原值（使用结束后还原）。</summary>
    private readonly Dictionary<PotionModel, List<(DynamicVar Var, decimal Original)>> _saved = new();

    public override async Task BeforePotionUsed(PotionModel potion, Creature? target)
    {
        //只处理自己的药水。
        if (potion.Owner?.Creature != Owner) return;

        var originals = new List<(DynamicVar, decimal)>();
        foreach (var dynVar in potion.DynamicVars.Values)
        {
            try
            {
                originals.Add((dynVar, dynVar.BaseValue));
                dynVar.BaseValue *= 2m;
            }
            catch (Exception e)
            {
                //个别变量可能不可写；跳过不影响其他变量。
                Godot.GD.PushError($"[StS2Mod] PotentPotionPower 变量翻倍失败: {e.Message}");
            }
        }
        _saved[potion] = originals;

        await Task.CompletedTask;
    }

    /// <summary>使用结束后还原翻倍（药水 OnUse 完成后触发，原版钩子 AbstractModel.AfterPotionUsed）。</summary>
    public override async Task AfterPotionUsed(PotionModel potion, Creature? target)
    {
        if (!_saved.Remove(potion, out var originals)) return;

        foreach (var (dynVar, original) in originals)
        {
            try
            {
                dynVar.BaseValue = original;
            }
            catch (Exception e)
            {
                Godot.GD.PushError($"[StS2Mod] PotentPotionPower 变量还原失败: {e.Message}");
            }
        }

        await Task.CompletedTask;
    }
}
