using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Patches.Content;
using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.CardRewardAlternatives;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Rewards;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using TrainerMod.Content.Cards;
using TrainerMod.Localization;

namespace TrainerMod.Content.Relics;

// 与普通牌奖励并列。只在点击后同步该玩家的选项下标，不把野兽选项加入牌组。
internal sealed class BeastRecruitReward(Player player, int start) : CustomReward(player)
{
    private static RewardType Kind;
    internal static void Register()
    {
        if (Kind != RewardType.None) return;
        Kind = CustomEnums.GenerateKey<RewardType>("TrainerMod", nameof(BeastRecruitReward));
        new BeastRecruitReward(null!, 1).Initialize();
    }

    protected override RewardType RewardType => Kind;
    protected override string IconPath => BoneWhistle.BeastIcon;
    public override LocString Description => new("cards", TrainerStrings.Prefix + "RECRUIT.prompt");
    public override bool IsPopulated => true;
    public override void Populate() { }
    public override void MarkContentAsSeen() { }

    // 普通战后读档从遗物重新生成。若奖励被保存为额外奖励，只需记录该档的首个选项。
    public override SerializableReward ToSerializable() =>
        new() { RewardType = Kind, PredeterminedModelId = BoneWhistle.Candidates(start)[0].Id };
    public override CreateRewardFromSave<CustomReward> DeserializeMethod => Restore;
    private static CustomReward Restore(SerializableReward save, Player owner)
    {
        int tier = new[] { 1, 4, 7 }.Single(i => BoneWhistle.Candidates(i)[0].Id == save.PredeterminedModelId);
        return new BeastRecruitReward(owner, tier);
    }

    private IReadOnlyList<BeastChoice> Offered => BoneWhistle.Candidates(start,
        Player.RunState?.Rng?.StringSeed is { } seed
            ? Omitted(start switch { 1 => "common:" + seed, 4 => "uncommon:" + seed, _ => seed }) : 3);

    internal static int Omitted(string seed)
    {
        uint hash = 2166136261;
        foreach (char c in seed) hash = unchecked((hash ^ c) * 16777619);
        return (int)(hash >> 30);
    }

    internal CardCreationResult[] Options() => Offered.Select(model =>
    {
        var option = (BeastChoice)model.ToMutable();
        option.Owner = Player;
        return new CardCreationResult(option);
    }).ToArray();

    internal bool Apply(BoneWhistle whistle, int? index)
    {
        if (whistle.Owner != Player || index is not (>= 0 and < 3)) return false;
        var bit = Offered[index.Value].Bit;
        whistle.Recruit(start, bit);
        return (whistle.RecruitedBeasts & bit) != 0;
    }

    protected override async Task<bool> OnSelect()
    {
        var whistle = Player.Relics.OfType<BoneWhistle>().FirstOrDefault();
        if (whistle == null || (whistle.RecruitedBeasts & BoneWhistle.TierMask(start)) != 0) return true;

        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint id = sync.ReserveChoiceId(Player);
        int? index;
        if (LocalContext.IsMe(Player))
        {
            var options = Options();
            CardRewardAlternative[] alternatives =
                [new("Skip", PostAlternateCardRewardAction.EndSelectionAndDoNotCompleteReward)];
            var overlays = NOverlayStack.Instance;
            var screen = NCardRewardSelectionScreen.ShowScreen(options, alternatives);
            try
            {
                // The native screen is null in headless test mode.
                index = screen == null ? null : await screen.OptionSelected();
                if (index is not (>= 0 and < 3)) index = null;
                sync.SyncLocalChoice(Player, id, PlayerChoiceResult.FromIndex(index));
            }
            catch (TaskCanceledException) when (screen != null)
            {
                // 退出战局时原版 _ExitTree 会取消尚未完成的选择，不能再写入新战局。
                return false;
            }
            finally
            {
                if (screen != null && GodotObject.IsInstanceValid(screen) && screen.IsInsideTree()
                    && !screen.IsQueuedForDeletion() && GodotObject.IsInstanceValid(overlays))
                    overlays!.Remove(screen);
            }
        }
        else index = (await sync.WaitForRemoteChoice(Player, id)).AsIndexOrNull();

        return Apply(whistle, index);
    }
}
