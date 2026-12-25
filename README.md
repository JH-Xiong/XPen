# XPen

面向现代定向越野赛事的线路设计与制图软件（基于开源项目 [Purple Pen](https://github.com/petergolde/PurplePen) 深度增强）。

Modernized orienteering course-setting and control-description software derived from [Purple Pen](https://github.com/petergolde/PurplePen).

---

## 下载与安装 / Download

请前往 **[GitHub Releases](https://github.com/JH-Xiong/XPen/releases)** 下载最新正式版本安装程序（`XPen_<version>_Setup.exe`）。

XPen 与原生 Purple Pen 相互独立安装（默认支持 `.xpen` 与 `.ppen` 文件），并在启动时或通过「**帮助 → 检查更新...**」自动检查 GitHub Releases 中的最新正式版本。

---

## 核心特色功能 / Highlights

- **类 PowerPoint 原位地图文字编辑（`XPen 2026` 格式）**：透明画布所见即所得输入、正上方浮动格式工具栏、`pt` 默认字号、局部字体/字号/粗斜体/严格符合 IOF 规范的 CMYK 颜色、白色描边、四角拖拽自然换行（不缩放字号）、以及旧版 `.ppen`/`.xpen` 文本框自动无损迁移。
- **团队赛自由点（Free Controls）**：支持团队赛路线中的自由检查点添加、排序、路线计算与拓扑视图完整支持。
- **智能整理检查点 & 统一检查点说明表排版**：支持一键重排检查点编号、跨路线说明表位置/列宽统一样式与格式刷复制。
- **ISInOM 2027 室内定向支持**：对齐 IOF ISInOM 2027（2027-01-01 生效）规范，支持带实心圆心检查点（`1703`）、`701` 起点 0.30 mm 线宽、`707` 标记路线 0.75 mm 虚线间隔、`1:700` 官方基准比例尺（保留 `1:800`）以及全部 8 项室内专用检查点说明表符号（含 `7.144` 门）。
- **PDF 中文自动回退与混排基线对齐**：英文字体（如 Roboto Condensed / Arial）混排中文自动回退嵌入，且屏幕、打印、PDF 与 OCAD 四端中英数字严格保持同一水平基线。
- **大位图金字塔缓存**：针对高分辨率栅格底图提供 `BitmapPyramidCache` 多级缩放加速。

---

## 从源码构建 / Build from Source

要求：.NET SDK（支持 `net48` 与 `net10.0-windows` 目标框架，Windows 环境）。

```powershell
dotnet build src/PurplePen/PurplePen_CS10.csproj -c Release -f net48
dotnet build src/PurplePen/PurplePen_CS10.csproj -c Release -f net10.0-windows
```

发布版本约定采用 SemVer 语义化版本号（例如 `v1.1.0`），仅对外发布不含预发布后缀的稳定正式版。

---

## 开源许可与致谢 / License & Credits

XPen 基于 Peter Golde 发起的开源项目 **Purple Pen**（BSD 3-Clause License）衍生开发，完整保留并遵守原项目的开源许可协议，详见 [LICENSE](LICENSE)。

---

## ☕ 赞助与支持 / Sponsor

XPen 完全免费开源；如果你喜欢这个项目并希望支持它的后续维护与功能开发，欢迎通过微信赞赏支持作者（赞赏仅用于支持 XPen 后续维护与中文本地化开发，原版 Purple Pen 请支持原作者）：

<p align="center">
  <img src="docs/sponsor-wechat.png" alt="支持 XPen 开源开发（微信赞赏码）" width="240" />
</p>
