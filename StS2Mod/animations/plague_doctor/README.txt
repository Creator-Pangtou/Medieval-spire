瘟疫医生 · 战斗动画序列帧素材目录
====================================

放置规则（放进来即生效，缺帧自动回退）：

  animations/plague_doctor/<状态>/frame_000.png
                                    frame_001.png
                                    frame_002.png …（连续编号，不能跳号）

  （2026-12-08 起与其他角色同构：不再有 male/female 子目录，也不再使用 relaxed 状态。）

  状态：
    idle     待机（43 帧，循环播放，24fps）
    attack   攻击（32 帧，播放一次后自动回待机，24fps）
    cast     施法（48 帧，播放一次后自动回待机，24fps）
    hurt     受击（32 帧，播放一次后自动回待机，24fps）
    die      死亡（32 帧，播放一次，停留末帧；复活事件触发时回待机，24fps）

  切帧不要手工做：源是 arts/plague-<状态>/spritesheet_1.{png,json}，在 E:/myprogram/tmod 下跑：
    python arts/make_sequence_frames.py --prefix=plague \
        --dst-dir=StS2Mod-beta/StS2Mod/animations/plague_doctor \
        --state=idle,attack,cast,hurt,die
  会按 JSON 矩形切帧、写到这里，并打印核对报告（--dry-run 只出报告；
  帧数比上次少时会自动清掉多余的 frame_NNN.png 与 .import）。

规格：
  - 透明背景 PNG；从 frame_000 开始连续编号（三位数）
  - idle/attack/cast/hurt 单帧画布 960×720；die 是 1280×720 横画布（见下）
  - 帧率表在 StS2ModCode/Animation/PlagueSequenceAnimator.cs 的 StateFpsOverride

基准（960×720 画布，idle frame_000 实测）：
  站姿高 694（α>0，= 游戏 GetUsedRect 口径）、脚底 y=712、水平中心 x=474.5。
  进游戏按"非透明区高度 ↔ 站高 275px"自动换算缩放，因此换画布/换取景不需要改代码。

die 说明：
  die 是 1280×720 横画布，人物与其余四态同比例（站姿高 680 vs 694、比例三口径 0.99~1.02），
  内容在画布中心附近，因此**不需要** StateAnchorOverride / StateScaleOverride 补偿；
  驱动器和别的角色不同，没有这两张表。

衔接说明：
  各状态素材的"站姿尺寸/脚底位置"应与 idle 一致（地面线 712~717，差 ≤5px），
  否则切回待机时会有"放大/缩小"跳感。

回退规则：
  某状态缺帧 → 该触发被忽略（保持当前动画，不会顶掉正在播的动作）；
  任何帧都没有 → 回退静态立绘 images/skins/plague_doctor_model.png，不黑屏不报错。

生效方式：
  帧文件放好后需要重新导出资源包（对 Claude 说"打包"），重进游戏即可看到动画。

驱动说明（给开发参考，美术可忽略）：
  状态切换由引擎触发广播（CreatureAnimationTriggerPatch：SetAnimationTrigger / AnimShake / StartDeathAnim）
  驱动 PlagueSequenceAnimator 切帧——只改工厂 %Visuals(Sprite2D) 的贴图，不替换节点。
