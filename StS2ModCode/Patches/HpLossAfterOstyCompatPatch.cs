using System;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using StS2Mod.PaladinCode.Powers;
using StS2Mod.StS2ModCode.Powers;
using StS2Mod.ThiefCode.Powers;

namespace StS2Mod.StS2ModCode.Patches;

/// <summary>
/// 0.115+ 的 **HP 损失钩子兼容层**。
///
/// 背景：<c>AbstractModel.ModifyHpLostAfterOsty</c> 在 v0.115.0 改了签名。本树按
/// `refs/beta-v0.111.0` 编译，那四个 <c>override</c> 在 0.115 运行时**不再绑定基类虚槽**
/// （变成同名的普通虚方法），引擎的虚调用落到基类 no-op —— 症状是：
/// **层数照常显示、图标照常存在，但减伤/免疫完全失效**。受影响的正好是本模组全部四处覆写：
///   · 圣骑士「韧性」<see cref="TenacityPower"/>（HP 损失 − 层数）
///   · 圣骑士「戒律」<see cref="DisciplinePower"/>（每次损失截到 上限−已失去）
///   · 学者「润滑」<see cref="LubricatePower"/>（HP 损失固定 3）
///   · 盗贼「隐匿」<see cref="StealthPower"/>（攻击伤害免疫）
///
/// 修法：**按名字**挂当前版本基类方法的 postfix（不关心 0.115 的新参数列表，只按名绑定
/// `__instance` / `target` / `props` / `__result`），对上述四个类型调用它们各自的同一段纯计算
/// 逻辑（<c>ApplyToHpLoss</c> / <c>ApplyHpLossImmunity</c>，与覆写共用，防止两处数值漂移）。
///
/// 为什么不会在 0.111–0.114 上重复结算：这几个 power 自己的 <c>override</c> 命中虚槽，
/// 虚调用**直接进覆写体**、根本不执行基类方法体 → 本 postfix 不会被触发。
/// 只有 0.115+（覆写失配、虚调用落到基类）时才会走到这里。两端语义一致，且无需知道新签名。
///
/// ⚠️ 钩子的分发语义（0.111/0.114 已核对）：<c>Hook.ModifyHpLost</c> 的 AfterOsty 阶段按
/// 监听者顺序逐个调用 `ModifyHpLostAfterOsty(target, 累计值, props, dealer, cardSource)`，
/// 每次返回值作为下一个的输入；postfix 修改 `__result` 与覆写返回同效（也会被记入 modifiers）。
/// ⚠️ 如果未来签名又变、连方法名都改了，这里会在挂载时报错（resolve_check 可查），到时需要跟进。
/// </summary>
[HarmonyPatch]
internal static class HpLossAfterOstyCompatPatch
{
    private static MethodBase? TargetMethod() =>
        AccessTools.Method(typeof(AbstractModel), "ModifyHpLostAfterOsty");

    [HarmonyPostfix]
    private static void Postfix(AbstractModel __instance, Creature target, ValueProp props,
        ref decimal __result)
    {
        try
        {
            switch (__instance)
            {
                //「韧性」：HP 损失 − 层数（低到 0）。
                case TenacityPower p when target == p.Owner:
                    __result = p.ApplyToHpLoss(__result);
                    break;

                //「戒律」：每次损失截到「上限 − 本回合已失去」。
                case DisciplinePower p when target == p.Owner:
                    __result = p.ApplyToHpLoss(__result);
                    break;

                //「润滑」：HP 损失固定 3（<1 的原样）。
                case LubricatePower p when target == p.Owner:
                    __result = p.ApplyToHpLoss(__result);
                    break;

                //「隐匿」：攻击伤害免疫（非攻击来源原样）。
                case StealthPower p:
                    __result = p.ApplyHpLossImmunity(target, props, __result);
                    break;
            }
        }
        catch (Exception e)
        {
            //兼容层绝不能把伤害结算拖垮：出问题就按原值放行。
            MainFile.Logger.Warn(
                $"[{MainFile.ModId}] HP 损失钩子兼容层异常（本次不修改）: {e.Message}");
        }
    }
}
