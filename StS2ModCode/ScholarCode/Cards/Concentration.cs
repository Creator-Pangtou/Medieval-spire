using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using StS2Mod.ScholarCode.Keywords;
using StS2Mod.ScholarCode.Powers;
using StS2Mod.ScholarCode.Animation;
using StS2Mod.ScholarCode.Vfx;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using Godot;

namespace StS2Mod.ScholarCode.Cards;

/// <summary>
/// 聚能（Concentration）——稀有技能：2 费（2026-12-02 作者由 3 费下调）。
/// **你的下一张法术牌额外受到 3（4）点智慧加成。**（可叠加、可跨回合保留、整叠消耗）
/// 加成由 SpellWisdom 查询，卡面、费用与结算使用同一数值。
/// </summary>
public sealed class Concentration : ScholarCard
{
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DynamicVar("Bonus", 3m)
    ];

    protected override IEnumerable<IHoverTip> ExtraHoverTips =>
        base.ExtraHoverTips.Concat(
        [
            HoverTipFactory.FromKeyword(ScholarKeywords.Wisdom)
        ]);

    public Concentration()
        : base(2, CardType.Skill, CardRarity.Rare, TargetType.Self)
    {
    }

    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        // 基类同步触发 Cast，然后才等待原版施法延迟。视觉层不增加等待。
        Task animation = base.BeforeCardPlayed(cardPlay);
        if (cardPlay.Card != this || Owner is not { } owner) return animation;
        try
        {
            var visuals = NCombatRoom.Instance?.GetCreatureNode(owner.Creature)?.Visuals;
            if (visuals?.GetNodeOrNull("%Visuals") is not Sprite2D sprite) return animation;
            foreach (var child in visuals.GetChildren())
            {
                if (child is not ScholarSequenceAnimator animator || animator.CastFrame == null) continue;
                uint serial = animator.CastSerial;
                bool fast = SaveManager.Instance.PrefsSave.FastMode is FastModeType.Fast or FastModeType.Instant;
                ConcentrationVfx.Attach(sprite, () =>
                    GodotObject.IsInstanceValid(animator) && serial == animator.CastSerial
                        ? animator.CastFrame : null, animator.OrbPosition, fast);
                break;
            }
        }
        catch (System.Exception e) { GD.PushWarning($"[Concentration] {e.Message}"); }
        return animation;
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (Owner is not { } owner) return;

        await PowerCmd.Apply<ConcentrationPower>(
            choiceContext, owner.Creature, DynamicVars["Bonus"].BaseValue, owner.Creature, this);
    }

    protected override void OnUpgrade()
        => DynamicVars["Bonus"].UpgradeValueBy(1m);
}
