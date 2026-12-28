using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace StS2Mod.StS2ModCode.Patches;

// BaseLib 的各类来源提示共用 FindModName(Type)。旧版没有该接口时跳过。
[HarmonyPatch]
internal static class ModSourceNamePatch
{
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> TargetMethods()
    {
        var resolver = AccessTools.TypeByName("BaseLib.Utils.WhatMod");
        if (resolver?.GetMethod("FindModName", new[] { typeof(Type) }) is { IsStatic: true } method
            && method.ReturnType == typeof(string))
            yield return method;
    }

    [HarmonyPostfix]
    private static void Postfix(Type __0, ref string? __result)
    {
        if (__0.Assembly == typeof(ModSourceNamePatch).Assembly && __result != null)
            __result = "Medieval Spire";
    }
}
