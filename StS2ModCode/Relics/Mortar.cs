using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using StS2Mod.StS2ModCode.Character;

namespace StS2Mod.StS2ModCode.Relics;

/// <summary>
/// 研钵（Mortar）——瘟疫医生的稀有遗物（2026-12-02 作者新增）。
/// **每当你在休息处调香时，获得 6 点最大生命值。**
///
/// 触发点在 <c>Spices/BlendRestSiteOption.OnSelect</c>：调香提交成功（非取消）后调用
/// <see cref="OnBlendAsync"/>。该选项在**每个 peer** 上都会执行（本地端调香后广播、
/// 远端等广播落地），所以两端都会为同一名玩家执行 GainMaxHp——多人联机确定性一致。
/// </summary>
[Pool(typeof(PlagueDoctorRelicPool))]
public sealed class Mortar : StS2Relic
{
    private const decimal MaxHpGain = 6m;

    public override RelicRarity Rarity => RelicRarity.Rare;

    /// <summary>
    /// 调香提交后调用（每个 peer、针对选择调香的玩家）。异常吞掉并记日志——
    /// 休息处流程零容错（同调香本身的处置口径）。
    /// </summary>
    public static async Task OnBlendAsync(Player player)
    {
        try
        {
            if (player.Relics.FirstOrDefault(relic => relic is Mortar) is not { } mortar) return;

            //闪光只在本人客户端播（其余端只执行活效果）。
            if (LocalContext.IsMe(player)) mortar.Flash();

            await CreatureCmd.GainMaxHp(player.Creature, MaxHpGain);
        }
        catch (Exception e)
        {
            Godot.GD.PushError($"[StS2Mod] 研钵的调香加最大生命值失败（已吞掉，不影响调香）: {e}");
        }
    }
}
