# 本地化工作流（Medieval Spire）

> 适用于任意目标语言；已落地：`jpn`、`zht`、`kor`、`esp`、`ptb`、`fra`（另有源语言 `eng`、既有 `zhs`）。
> 范围与硬性规则见 `HANDOFF.md`；术语表见 `glossary.<lang>.md`；子代理提示词见 `agent_prompt.md`。

## 目录

- 源：`StS2Mod/localization/eng/`（15 张表，1,861 键）
- 目标：`StS2Mod/localization/<lang>/`
- 构建同步：`StS2Mod.csproj` 的 `SyncBetaLocAlias` 会把 `StS2Mod/localization/**/*.json` 复制到 `StS2ModBeta/localization/`，不要手改副本。

## 1. 生成分块

```bash
python tools/localization/make_chunks.py
```

- 先按**唯一英文字符串**去重（同文同译），标题与正文分开。
- 输出到 `build/loc-jpn/chunks/`：
  - `titles.NN.eng.json` / `titles.NN.context.json`
  - `values.NN.eng.json`
  - `manifest.json`
- 键为英文原文，值为空串。子代理只填 value。

## 2. 翻译

- 标题块先翻，生成 `build/loc-jpn/names.jpn.json` 供正文块统一专有名词。
- 每个块交给一个独立子代理，提示词用 `agent_prompt.md` 模板。
- 子代理把结果写到 `build/loc-jpn/translated/<同名>.jpn.json`。
- 子代理自检：
  ```bash
  python tools/localization/check_chunk.py --src <src> --dst <dst>
  ```

## 3. 合并

```bash
python tools/localization/merge_chunks.py --check   # 只检查覆盖
python tools/localization/merge_chunks.py           # 写 jpn 表 + names.jpn.json
```

- 按英文键顺序输出；键集、键序与 eng 完全一致。
- `*-attack` 这类对话枚举值原样复制，不翻译。

## 4. 机械校验

```bash
python tools/localization/validate_loc.py --lang jpn
```

检查：
- JSON 合法、键集/键序一致、无空值
- 占位符（变量名 + `:diff()` / `:energyIcons()` 等语义后缀）
- `!D!`/`!B!`
- 方括号标签
- `*` / `$` 数量、`#` 前缀、`\n` 数量

不做语言审校。

## 5. 构建检查（不部署）

```bash
dotnet build StS2Mod.csproj -c Debug -p:ModsPath=E:/tmp/loc-jpn-check/
```

然后用 Godot `ProjectSettings.load_resource_pack` 检查：
- `res://StS2Mod/localization/jpn/*.json` 全部能加载
- `StS2ModBeta/localization/jpn/*.json` 已由 csproj 同步存在

## 6. 禁止事项

- 不要部署到游戏 Mods 目录（除非用户明确说「部署」）。
- 不要发工坊/改版本/改 `workshop.json`/改 tags（除非用户明确说「发布」）。
- 不要改键名、不要改其他语言表。

## 7. 多语言（zht / kor / esp / ptb / fra）

### 共享切块

```bash
python tools/localization/make_chunks.py --out build/loc-i18n/chunks --title-max 320 --value-chars 15000
```

输出 9 块（2 标题 + 7 正文），供 zht/kor/esp/ptb/fra 共用。各语言只写自己的 `build/loc-<lang>/translated/*.<lang>.json`。

### 各语言命令

```bash
# 标题块先翻，再生成名称表
python tools/localization/build_names.py --lang kor
# 正文块翻完后合并 + 校验
python tools/localization/merge_chunks.py --lang kor
python tools/localization/validate_loc.py --lang kor
python tools/localization/check_names.py --lang kor
```

`merge_chunks.py` 内置各语言的人称代词与同名键覆盖（如韩语 정진 / 西语 Perfeccionamiento / 葡语 Aperfeiçoamento / 法语 Perfectionnement）。

### zht 特例

zht 以 zhs 为底本转换：

```bash
python tools/localization/make_zht.py      # OpenCC s2twp
python tools/localization/patch_zht.py     # 对齐官方 zh-TW 术语 + 结构修正
python tools/localization/validate_loc.py --lang zht
```

术语表：`glossary.zht.md`（以 zhs 术语为基准，官方 zh-TW 差异见该文件）。
