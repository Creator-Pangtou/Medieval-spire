吟游诗人 · 战斗动画序列帧素材目录
====================================

放置规则（放进来即生效，缺帧自动回退）：

  animations/bard/<状态>/frame_000.png
                        frame_001.png
                        frame_002.png …（连续编号，不能跳号）

  状态：
    idle     待机（24 帧，循环播放）
    attack   攻击（25 帧，播放一次后自动回待机）
    cast     施法（25 帧，播放一次后自动回待机）
    hurt     受击（26 帧，播放一次后自动回待机）
    die      死亡（49 帧，播放一次，停留末帧；复活事件触发时回待机）

  切帧不要手工做：源是 arts/bard-<状态>/spritesheet_1.{png,json}，
  跑 python arts/make_sequence_frames.py 会按 JSON 矩形切帧、写到这里，并打印核对报告
  （--dry-run 只出报告；帧数比上次少时会自动清掉多余的 frame_NNN.png 与 .import）。

规格：
  - 透明背景 PNG；从 frame_000 开始连续编号（三位数）
  - 帧率：24fps（素材即 24fps 源）；按状态可改
    BardModCode/Animation/BardSequenceAnimator.cs 的 StateFpsOverride 表
  - idle/attack/cast/hurt 单帧画布 720×960；die 是 1280×720 横画布（见下）

基准（720×960 画布，idle frame_000 实测）：
  站姿高 922（α>16）/ 926（α>0，= 游戏 GetUsedRect 口径）、脚底 y=952、水平中心 x=413。
  进游戏按"非透明区高度 ↔ 站高 250px"自动换算缩放，因此换画布/换取景不需要改代码。
  其余三态共用同一画布、地面线 950～952（差 ≤2px），切帧时**不动位置与缩放**。

die 的特殊处理：
  die 是单独一版分镜——横画布 1280×720，人物比上面四态小约 26%
  （站姿高 665 vs 922、头宽 117 vs 158、面积比 0.56）。
  驱动器对 die 单独做两项补偿，都写在 BardSequenceAnimator.cs 里：
    StateAnchorOverride[die] = (351, 692)   ← die 画布内的脚底中点，摆到与站立同一个地面点
    StateScaleOverride[die]  = 1.36         ← 比例补偿（三口径 1.39/1.33/1.36 取中值）
  若哪天重渲了 die 分镜（与其它状态同比例同画布），把这两项删掉即可。
  游戏里若看着死亡时偏大/偏小，只在 1.30～1.45 之间微调 StateScaleOverride[die]。

衔接说明：
  各状态末帧与 idle 首帧的差异均 ≤ 该状态自身的帧间运动量，因此不需要补衔接帧。
  idle 循环首尾差 3.52（帧间中位 1.13）——约 2.5 步的量，循环时可能有一点点顿；
  若在意，可在切片脚本里于首尾之间插 1 张 0.5 混合帧（Plague 收招帧同法）。

回退规则：
  某状态缺帧 → 该触发被忽略（保持当前动画，不会顶掉正在播的动作）；
  五态全无帧 → 回退静态立绘 images/skins/model.png，不黑屏不报错。

生效方式：
  帧文件放好后需要重新导出资源包（对 Claude 说"打包"），重进游戏即可看到动画。

驱动说明（给开发参考，美术可忽略）：
  状态切换由引擎触发广播（CreatureAnimationTriggerPatch：SetAnimationTrigger / AnimShake /
  StartDeathAnim）驱动 BardSequenceAnimator 切帧——它只改工厂 %Visuals(Sprite2D) 的贴图，
  不替换节点（替换会让 % 唯一名解析失效）。
