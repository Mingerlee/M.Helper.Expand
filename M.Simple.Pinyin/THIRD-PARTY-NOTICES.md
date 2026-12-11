# 拼音数据来源与授权

本包的转换器、词组匹配和示例代码由本项目实现；单字拼音数据来自 Unicode Unihan 字段，经 mozillazg/pinyin-data 项目整理。

- 上游项目：https://github.com/mozillazg/pinyin-data
- 固定版本：`056e333e26926c3f532519264ec32a6c71aafed2`
- 只使用 `kMandarin.txt`、`kHanyuPinyin.txt`、`kXHC1983.txt`；不使用合并后的 `pinyin.txt` 或 CC-CEDICT 数据。
- 上游整理代码/文件授权：MIT，Copyright (c) 2016 mozillazg。完整文本见 `licenses/pinyin-data-MIT.txt`（源码目录为 `Licenses`）。
- 原始 Unicode 数据授权：Unicode License v3，Copyright © 1991-2026 Unicode, Inc.。完整文本见 `licenses/Unicode-3.0.txt`。
- Unicode 数据说明：https://www.unicode.org/reports/tr38/
- 本项目移除声调并将 ü 归一为 v，合并去重且保留来源顺序；`kMandarin` 的读音优先。另补充 `〇 = ling`、`𠮷 = ji`（吉的异体字）。
- `Data/phrases.tsv` 是本项目维护的小型常用词组表，不引入外部词组词典。

NuGet 包同时包含本说明、两份授权全文和 `data/source-manifest.json`；后者记录数据地址、固定提交、SHA-256、归一化规则与覆盖数量。运行时的词典内嵌在 DLL 中，不联网下载。
