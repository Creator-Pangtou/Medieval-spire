using System;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts; // CustomRestSiteOption
using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using StS2Mod.StS2ModCode.Relics; // Mortar

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 休息处"调香"选项（由神秘/奇异香囊授予，见 SachetRelic.TryModifyRestSiteOptions）。
/// 语义（用户已定）：确认后才提交，取消或外部销毁不消耗次数。
/// 各端通过原版选择同步器取得相同的槽位，再统一结算。
/// </summary>
public sealed class BlendRestSiteOption : CustomRestSiteOption
{
    public BlendRestSiteOption(Player owner) : base(owner) { }

    /// <summary>大写唯一：决定 rest_site_ui 表键 OPTION_BLEND.name/.description。</summary>
    public override string OptionId => "BLEND";

    /// <summary>选项图标：专属调香图（128×128，images/spices/blend.png）。</summary>
    public override string? CustomIconPath => $"{MainFile.ResPath}/images/spices/blend.png";

    /// <summary>供 UI 补丁在按钮下方显示剩余免费次数。</summary>
    public Player Player => Owner;

    public int FreeBlendCount => SpiceLoadout.GetFreeBlends(Owner);

    /// <summary>微型帐篷：休息处可以选任意数量选项，免费调香次数永不消耗。</summary>
    public static bool HasMiniatureTent(Player player) =>
        player.Relics.Any(r => r.Id.Entry == "MINIATURE_TENT");

    public override async Task<bool> OnSelect()
    {
        try
        {
            var slots = await BlendSession.ChooseAsync(Owner);
            if (slots == null) return false;
            SpiceLoadout.ApplyEquip(Owner, slots);
            bool free = SpiceLoadout.TryConsumeFreeBlend(Owner);

            try
            {
                await Mortar.OnBlendAsync(Owner);
            }
            catch (Exception e)
            {
                MainFile.Logger.Warn($"[spice-sync] player={Owner.NetId} 研钵效果异常（调香已生效） {e}");
            }
            if (free) FreeBlendRestSiteState.MarkSkipDisable(Owner.NetId);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        catch (Exception e)
        {
            GD.PushError($"[StS2Mod] 调香选项异常 player={Owner.NetId} {e}");
            return false;
        }
    }
}
