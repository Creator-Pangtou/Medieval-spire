using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using StS2Mod.StS2ModCode.Extensions;

namespace StS2Mod.PaladinCode.Cards;

/// <summary>
/// 休息处「祷告」选项（由牌组里的「信念」添加）。
/// 选择后把那张信念变化为「突破自我」。
///
/// 标题/描述走 `rest_site_ui` 表的 `OPTION_PRAY.name/.description`
/// （`MainFile` 里注册该自定义表）；图标走本模组自己的 128×128 图。
/// </summary>
public sealed class PrayRestSiteOption : CustomRestSiteOption
{
    private readonly Faith _card;

    public PrayRestSiteOption(Player owner, Faith card)
        : base(owner)
    {
        _card = card;
    }

    public override string OptionId => "PRAY";

    public override string? CustomIconPath => "charui/paladin/pray.png".ImagePath();

    public override async Task<bool> OnSelect()
    {
        if (_card.Pile?.Type != PileType.Deck) return false;

        await CardCmd.TransformTo<SelfTranscendence>(_card);
        return true;
    }
}
