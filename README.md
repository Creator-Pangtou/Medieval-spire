# 中古尖塔 · Medieval Spire

《杀戮尖塔 2》模组，包含瘟疫医生、吟游诗人、盗贼、圣骑士、学者和驯兽师。[Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3796794054)

v6.0.0 已合并驯兽师。启用合并版前请停用独立版 TrainerMod，避免重复注册模型和补丁。六个角色均支持简体中文、繁体中文、英语、日语、韩语、西班牙语、法语、巴西葡萄牙语和俄语。

启用驯兽师后，从百科底部打开「野兽图鉴」。选择野兽后可以播放动画，悬停查看带图标的特性说明。点击实验兽的三个形态按钮可切换预览，双头和三头形态还可播放复活动画。

当前版本为 v6.1.5，详见[更新日志](CHANGELOG.md)。发布版本以创意工坊更新日志为准。卡牌插画使用 AI 制作。

## 开发环境

使用 .NET 9 SDK、Godot 4.5.1 .NET 版和本机的游戏程序集。项目从 NuGet 恢复 BaseLib 等依赖。游戏路径通过 Sts2PathDiscovery.props 探测，如需覆盖，在项目根目录创建 local.props 并按本机安装位置填写。

```xml
<Project>
  <PropertyGroup>
    <Sts2Path>D:/SteamLibrary/steamapps/common/Slay the Spire 2</Sts2Path>
    <Sts2DataDir>$(Sts2Path)/data_sts2_windows_x86_64</Sts2DataDir>
    <GodotPath>D:/Godot/Godot_v4.5.1-stable_mono_win64.exe</GodotPath>
  </PropertyGroup>
</Project>
```

## 编译和验证

在项目根目录使用 PowerShell。以下命令将产物写入本地 build 目录，避免覆盖正在使用的模组。

```powershell
dotnet build StS2Mod.csproj -c Debug "-p:ModsPath=$PWD/build/" -p:IsInnerGodotExport=true -p:GodotPath=
./tools/regression/check.ps1
```

导出完整资源包前，用 Godot .NET 打开一次项目并导入资源。配置好 GodotPath 后执行以下命令。

```powershell
dotnet build StS2Mod.csproj -c Debug "-p:ModsPath=$PWD/build/"
```

## 维护位置

- StS2ModCode 包含角色、卡牌、遗物、战斗逻辑和补丁。学者智慧计算入口在 ScholarCode/Utils/SpellWisdom.cs。
- 驯兽师逻辑在 StS2ModCode/TrainerCode，资源在 StS2Mod/trainer。商店和休息处依赖游戏原生节点，由 addons/trainer_scenes 在导出时写入原始场景。请保持该导出插件启用。
- StS2Mod 包含场景、音效、美术和本地化。编辑 StS2Mod/localization，导出时会生成 StS2ModBeta/localization 别名。
- 选人骨骼数据由 `python tools/selection_spine.py` 生成。修改后重新导出资源包。战斗骨骼资源位于 StS2ModCode/Animation/Spine。
- CardEffects 包含卡牌特效和嵌入资源。tools 和 docs 包含回归检查与翻译工具。
- 海克斯拓展包在同账号的 MedievalHextech 仓库。将两个仓库并排克隆，保留本仓库目录名 StS2Mod-beta，先编译本项目，再编译拓展包。

请勿提交本机配置、游戏程序集或打包产物。联机测试请让所有参与者使用同一套构建。
