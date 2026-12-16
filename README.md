# 中古尖塔 · Medieval Spire

《杀戮尖塔 2》模组，包含瘟疫医生、吟游诗人、盗贼、圣骑士和学者。[Steam 创意工坊](https://steamcommunity.com/sharedfiles/filedetails/?id=3796794054)

当前版本为 v5.7.0，包含五位角色的 Spine 战斗动画和动态选人场景。发布版本以创意工坊更新日志为准。卡牌插画使用 AI 制作。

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
- StS2Mod 包含场景、音效、美术和本地化。编辑 StS2Mod/localization，导出时会生成 StS2ModBeta/localization 别名。
- 选人骨骼数据由 `python tools/selection_spine.py` 生成。修改后重新导出资源包。战斗骨骼资源位于 StS2ModCode/Animation/Spine。
- CardEffects 包含卡牌特效和嵌入资源。tools 和 docs 包含回归检查与翻译工具。
- 海克斯拓展包在同账号的 MedievalHextech 仓库。将两个仓库并排克隆，保留本仓库目录名 StS2Mod-beta，先编译本项目，再编译拓展包。

请勿提交本机配置、游戏程序集或打包产物。联机测试请让所有参与者使用同一套构建。
