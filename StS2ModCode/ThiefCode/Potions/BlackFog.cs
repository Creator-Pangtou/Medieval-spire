using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using StS2Mod.StS2ModCode;                            // MainFile
using StS2Mod.StS2ModCode.Extensions;
using StS2Mod.ThiefCode.Character;
using StS2Mod.ThiefCode.Utils;

namespace StS2Mod.ThiefCode.Potions;

/// <summary>
/// 黑雾（Black Fog）—— 盗贼专属**稀有**药水。
/// **从一场非 Boss 的战斗中逃离，不获得任何奖励**（与杀戮尖塔 1 的烟雾弹同效）。
/// 多人游戏中一旦有人打出，**这场战斗对所有人都结束**、所有人都拿不到奖励。
///
/// ## 怎么"逃离"
/// 本体没有"玩家逃离战斗"的现成开关（反编译核对过：`CreatureCmd.Escape` 只服务怪物逃跑 ——
/// 假人计时、盗宝跳虫那几处；`LoseCombat`/`_pendingLoss` 是**战败**路径，不能用）。
/// 本体的做法是"**战斗结束 = 场上没有存活的 primary 敌人**"（`CombatManager.IsEnding`），
/// 所以这里让**所有敌人撤离**（<see cref="CreatureCmd.Escape"/>，它会把生物移出战斗状态）——
/// 战斗随即按正常流程收尾，而"不给奖励"由
/// <see cref="Patches.EscapedCombatRewardPatch"/> 拦在本体自己那条无奖励分支上。
/// 命令是在药水的（已同步的）使用动作里逐个 await 的 → **两端一致、所有人共享同一次战斗结束** ✓。
///
/// ## 离场动画（作者指定：角色翻转，然后向左平移出屏幕）
/// 只有**视觉**，且两端的 `OnUse` 都会跑、各自的 `NCombatRoom` 里都有这个角色的节点 →
/// 各客户端都会看到同一段离场。失败一律吞掉（纯视觉，绝不能把"逃离"这条链带断）。
///  · **翻转**：`%Visuals` 的 `Scale.X` 取负 = 转身（与本体 `SurroundedPower` 的转身同一手法，
///    且角色序列帧驱动器会**保留**这个符号，见 <c>BardSequenceAnimator.ApplyStateTransform</c> 的注释）；
///    再原地转一整圈（`rotation` 到 -2π，转完可视朝向回到原样，所以不用还原）；
///  · **平移**：把整个 `NCreature` 节点向左推一个屏宽以上（视口宽度为准）。
///    角色节点的位置由引擎在**每场战斗开场**重新摆，这里推走不需要还原 ✓。
///
/// ## 非 Boss + 战斗中才能用
/// <see cref="PassesCustomUsabilityCheck"/>：不在战斗中、或当前是 **Boss 房**（`RoomType.Boss`）
/// 就返回 false → 药水的使用按钮直接置灰（本体 <c>FoulPotion</c> 用的就是这个口子）。
/// 精英战可以用（与杀戮尖塔 1 的烟雾弹一致）。
///
/// ⚠️ 图标：找 `images/potions/black_fog.png`（256×256），**目前没有图** → 回退本体占位图。
/// </summary>
[Pool(typeof(ThiefPotionPool))]
public sealed class BlackFog : CustomPotionModel
{
    /// <summary>原地转一整圈用的时间。</summary>
    private const float FlipSeconds = 0.35f;

    /// <summary>向左滑出屏幕用的时间。</summary>
    private const float SlideSeconds = 0.5f;

    /// <summary>拿不到视口宽度时的兜底滑行距离（够出屏即可）。</summary>
    private const float SlideFallbackDistance = 1600f;

    /// <summary>稀有：进药水奖励池按稀有档掷骰。</summary>
    public override PotionRarity Rarity => PotionRarity.Rare;

    /// <summary>逃离是战斗内行为。</summary>
    public override PotionUsage Usage => PotionUsage.CombatOnly;

    /// <summary>效果是全场（所有敌人撤走），没有可选的落点 → Self（本体那批无目标药水同款）。</summary>
    public override TargetType TargetType => TargetType.Self;

    /// <summary>图标：把图放到 images/potions/black_fog.png 即自动生效（缺时回退原版占位图）。</summary>
    public override string? CustomPackedImagePath => "black_fog.png".PotionImagePath();
    public override string? CustomPackedOutlinePath => "black_fog_outline.png".PotionImagePath();
    public override string? CustomLargeImagePath => CustomPackedImagePath;

    /// <summary>战斗中、且不是 Boss 房才让用（见类注释）。</summary>
    public override bool PassesCustomUsabilityCheck
    {
        get
        {
            if (!CombatManager.Instance.IsInProgress) return false;
            return !IsBossFight;
        }
    }

    /// <summary>当前是不是 Boss 房（精英不算 —— 与杀戮尖塔 1 的烟雾弹一致）。</summary>
    private bool IsBossFight => Owner.RunState.CurrentRoom is CombatRoom { RoomType: RoomType.Boss };

    protected override async Task OnUse(PlayerChoiceContext choiceContext, Creature? target)
    {
        //双保险：UI 已禁用，但流程上再挡一次（别让脚本/联动绕过）。
        if (IsBossFight) return;
        //战斗已经在收尾了就别再动（同 CreateRandomToolInHand 的守门口径）——
        //在结束流程里撤敌人会跟本体的收尾抢时序。
        if (CombatManager.Instance.IsOverOrEnding) return;
        if (Owner.Creature?.CombatState is not { } combatState) return;

        //① 先离场（视觉），② 再记账，③ 最后撤走所有敌人把战斗收掉。
        await PlaySlipAway();

        EscapedCombatSave.MarkEscaped(Owner, Owner.RunState.TotalFloor);

        //快照后再逐个撤（Escape 会把生物移出战斗状态，边遍历边改会炸）。
        foreach (Creature enemy in combatState.Enemies.Where(e => e.IsAlive).ToList())
        {
            await CreatureCmd.Escape(enemy);
        }
    }

    /// <summary>转身 + 原地转一圈 + 向左滑出屏幕；纯视觉，任何异常都吞掉。</summary>
    private async Task PlaySlipAway()
    {
        try
        {
            if (Owner.Creature is not { } creature) return;
            if (NCombatRoom.Instance?.GetCreatureNode(creature) is not { } node) return;

            //① 转身（Scale.X 取负）+ 原地转一整圈。
            if (node.GetNodeOrNull<Sprite2D>("%Visuals") is { } visuals)
            {
                visuals.Scale = new Vector2(-visuals.Scale.X, visuals.Scale.Y);
                Tween flip = visuals.CreateTween();
                flip.TweenProperty(visuals, "rotation", -Mathf.Tau, FlipSeconds).SetEase(Tween.EaseType.InOut);
                await Cmd.Wait(FlipSeconds);
            }

            //② 向左推出屏幕（按视口宽度算，取不到就用兜底距离）。
            float distance = node.IsInsideTree()
                ? Mathf.Max(1200f, node.GetViewportRect().Size.X)
                : SlideFallbackDistance;
            Tween slide = node.CreateTween();
            slide.TweenProperty(node, "position:x", node.Position.X - distance, SlideSeconds)
                 .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Cubic);
            await Cmd.Wait(SlideSeconds);
        }
        catch (System.Exception e)
        {
            //纯视觉：失败也要让药水正常生效（否则就是白用一瓶）。
            MainFile.Logger.Warn($"[{MainFile.ModId}] 黑雾的离场动画失败（忽略）: {e.Message}");
        }
    }
}
