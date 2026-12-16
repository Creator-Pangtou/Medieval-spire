瘟疫医生专属遗物——代码模板
================================

本目录放三个遗物代码模板（均以 .cs.txt 结尾，故意不参与编译）：

  Template_1_CombatStart.cs.txt   形态 1：战斗开始一次性效果（仿现有神秘香囊 SecretRemedy）
  Template_2_PerTurn.cs.txt       形态 2：每回合触发 + 计数器显示 + 存档字段
  Template_3_EventDriven.cs.txt   形态 3：事件驱动（回血检测 / 静态事件订阅 / 击杀钩子）

为什么是 .txt 而不是 .cs？
  模组 csproj 全量编译 **/*.cs，且 ModAnalyzers 要求每个模型必须带 [Pool] 特性 +
  本地化条目（relics.json）。半成品 .cs 会直接炸构建，所以模板存为 .txt 零风险。

激活流程（照做即可）：
  1. 复制需要的模板：cp Template_X.cs.txt ../你的类名.cs
     （放 StS2ModCode/Relics/ 下，类名即遗物 id 来源：类名 PlagueVial -> id STS2MOD-PLAGUE_VIAL）
  2. 改类名、填 Rarity、填效果逻辑（模板里有 TODO 标注的替换点）
  3. 在 StS2Mod/localization/zhs/relics.json 和 eng/relics.json 各加 3 条 key
     （title / description / flavor，两个文件都要加，漏了编译报错）
  4. 图标：python arts/make_relic_art.py <源图> <遗物名小写>
  5. dotnet build StS2Mod/StS2Mod.csproj，进游戏验证

设计文档：项目根 /e/myprogram/tmod/relics.md（含稀有度对照表、power 清单、钩子清单、完整接入清单）。
