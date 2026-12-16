using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Patches.Content;   // CustomEnums（GenerateKey）
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips; // HoverTip / IHoverTip
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;   // RewardType
using MegaCrit.Sts2.Core.Saves.Runs; // SerializableReward

namespace StS2Mod.StS2ModCode.Spices;

/// <summary>
/// 香料掉落的战后奖励条目（BaseLib CustomReward）。
/// 载荷=SpiceId（复用 SerializableReward.PredeterminedModelId）；选中 → 入收藏。
/// 跳过=奖励屏默认语义（规则已定：跳过后本局不再补发）。
/// 注册：CustomRewardPatches 为 internal，公开通道是基类 CustomReward.Initialize()——
/// 用一次"占位实例"在启动时完成 RewardType 键生成 + 反序列化注册（幂等；之后所有实例构造复用）。
/// 注意：RewardType 数值 = GenerateKey 的确定性哈希，重启后重算同值，存档兼容。
/// </summary>
public sealed class SpiceDropReward : BaseLib.Abstracts.CustomReward
{
    private const string RewardTextKey = "spice_reward_text";

    /// <summary>要给的香料（canonical id；null=空奖励，防御用）。</summary>
    public ModelId? SpiceId;

    private static RewardType _type;
    private static bool _registered;

    public SpiceDropReward(Player player) : base(player)
    {
        EnsureRegistered();
    }

    protected override RewardType RewardType => _type;

    public override bool IsPopulated => true;

    public override LocString Description
    {
        get
        {
            string title = SpiceId is { } id && ModelDb.GetByIdOrNull<SpiceModel>(id) is { } spice
                ? (new LocString("spices", spice.TitleLocKey).Exists()
                    ? new LocString("spices", spice.TitleLocKey).GetFormattedText()
                    : spice.TitleLocKey)
                : (SpiceId?.ToString() ?? "");

            LocString text = new("spices", RewardTextKey);
            if (!text.Exists())
            {
                // 兜底：表缺键也不至于显示为空/异常文案
                LocString fallback = new("gameplay_ui", "SPICE_REWARD_FALLBACK");
                fallback.Add("spice", title);
                return fallback;
            }
            text.Add("spice", title);
            return text;
        }
    }

    /// <summary>香料专属图标；无贴图（如治愈草）回退香囊遗物占位图。</summary>
    protected override string IconPath =>
        SpiceId is { } sid && SpiceModel.TryLoadIcon(sid) != null
            ? SpiceModel.IconPathFor(sid)
            : $"{MainFile.ResPath}/images/relics/secret_remedy.png";

    /// <summary>
    /// 悬停浮层（NRewardButton 聚焦时 Show(Reward.HoverTips) = ExtraHoverTips）：
    /// 标题=香料名，描述=当前香囊档位下的效果句（含 [gold] 标签，悬停面板 MegaRichTextLabel 原生解析）。
    /// </summary>
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if (SpiceId is not { } id || ModelDb.GetByIdOrNull<SpiceModel>(id) is not { } spice)
                return [];

            SachetGrade grade = Player.Relics.OfType<ISachetModel>().FirstOrDefault()?.Grade ?? SachetGrade.Mysterious;
            string effect = spice.GetEffectText(grade);
            List<IHoverTip> tips = [new HoverTip(new LocString("spices", spice.TitleLocKey), effect)];
            return tips;
        }
    }

    public override CreateRewardFromSave<CustomReward> DeserializeMethod => CreateFromSerializable;

    public override SerializableReward ToSerializable() =>
        new() { RewardType = _type, PredeterminedModelId = SpiceId ?? null! };

    public static SpiceDropReward CreateFromSerializable(SerializableReward save, Player player) =>
        new(player) { SpiceId = save.PredeterminedModelId };

    public override void Populate() { }

    public override void MarkContentAsSeen() { }

    protected override async Task<bool> OnSelect()
    {
        if (SpiceId is { } id)
            SpiceLoadout.AddOwned(Player, id);
        return true;
    }

    /// <summary>MainFile.Initialize 调一次；构造器也会兜底调用（幂等）。</summary>
    public static void RegisterSelf() => EnsureRegistered();

    private static void EnsureRegistered()
    {
        if (_registered)
            return;
        _registered = true;

        _type = CustomEnums.GenerateKey<RewardType>("sts2mod", nameof(SpiceDropReward));

        // 公开注册入口是实例方法 Initialize()（内部访问 internal 补丁类）；
        // 注册只依赖 RewardType/DeserializeMethod 两个与 Player 无关的虚成员，占位实例注册后即弃。
        var dummy = new SpiceDropReward(null!);
        dummy.Initialize();
    }
}
