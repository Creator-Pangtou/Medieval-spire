# 子代理提示词模板（日语本地化）

> 用法：把下面尖括号内容替换成本次分块的实际路径，整段作为子代理任务。
> 一个子代理只处理一个块，不碰其他文件。

---

你是 Medieval Spire 模组的 EN→JA 游戏本地化译者。你的任务只是**翻译落地**，不做语言审校，不改键名，不改 JSON 结构，不改其他文件。

## 必读

1. 术语与文体：`docs/localization/glossary.jpn.md`
2. 源块：`<SRC_CHUNK>`（JSON，key 是英文原文，value 为空）
3. 上下文（存在则读）：`<CONTEXT_CHUNK>`
4. 如果是描述/文本块（values），读 `build/loc-jpn/names.jpn.json`：这是已经定稿的卡名/能力名/遗物名/角色名对照。描述里提到的专有名词必须与其中译名完全一致。
5. 如果是标题块（titles），参考上下文文件判断词义；卡名/能力名同名的条目会由合并脚本自动统一，不需要你处理其他块。

## 任务

把源块 JSON 的**每一个 value** 译成日语，**key 原样保留**，写到 `<DST_CHUNK>`。

- 输出必须是合法 JSON、UTF-8、LF；对象结构与源块完全一致（key 顺序也保持一致）。
- 不要输出 Markdown 代码围栏、注释、解释文字；文件里只有 JSON。
- 每个 value 都必须有译文，不能留空，不能保留英文（专有名词如 `HP`、`BaseLib`、`Medieval Spire`、`res://...` 除外）。

## 硬性要求（会被机械校验）

- 占位符 `{...}` 原样保留变量名和语义后缀：`{Damage:diff()}`、`{Block:diff()}`、`{Amount}`、`{Energy:energyIcons()}`、`{energyPrefix:energyIcons(1)}`。
- `{IfUpgraded:show:A|B}` 保留 `IfUpgraded:show:` 和 `|`，只翻译 A/B。
- `{Cards:plural:card|cards}` 这类复数占位符：日语可直接写 `{Cards}枚` / `{Cards:diff()}枚`，保留 `Cards` 变量。
- `!D!`、`!B!`、`!CD!`、`!CB!` 原样。
- `[gold]`/`[/gold]`、`[blue]`/`[/blue]`、`[red]`、`[green]`、`[purple]`、`[img]...[/img]` 等标签成对保留、数量不变。
- 值开头的 `#` 必须保留；源文没有 `#` 的不要加。
- `*关键词*`、`$关键词$` 成对保留；不要新增或删除星号。
- `\n` 数量与源文完全一致（卡牌一句一行）。
- 标题不加「。」；卡牌/能力描述句末加「。」。
- `#` 值里不要引入新的 ASCII `-` `+` `*` `$`（SimpleLoc 语法）；需要时用全角「＋」「－」「＊」「＄」或「〜」「・」。

## 文体

- 常体（だ・である调），例如「3ダメージを与える。」「[gold]ブロック[/gold]5を得る。」「[gold]脱力[/gold]2を付与する。」
- 一句一行；标点用「。」「、」「・」「「」」，正文不用 ASCII 逗号/句号。
- 卡牌/能力/遗物说明简洁，不添加源文没有的信息。
- 标题用体言止め，不加句号。

## 自检（必须执行）

```bash
python tools/localization/check_chunk.py --src <SRC_CHUNK> --dst <DST_CHUNK>
```

输出必须是 `0 missing, 0 extra, 0 structural problem(s)`（unchanged 提示需要你确认是否专有名词）。如果不通过，修正后重跑，直到通过。

完成时只回复：输出文件路径 + 条目数 + 自检结果。
