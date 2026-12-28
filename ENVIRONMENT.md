# 开发与测试环境

## 编辑器

- Unity **6000.7.1f1**（修订号 `d6f3d73be958`）
- 打包需要的模块：Windows Build Support（脚本后端为默认的 Mono）、WebGL Build Support
- 渲染：内置渲染管线，Gamma 色彩空间
- 输入：旧版 Input Manager（`activeInputHandler = 0`）。Unity 6000.7 会提示它已弃用

## 包版本锁定

直接依赖（见各工程 `Packages/manifest.json`，完整锁定见 `Packages/packages-lock.json`）：

| 包 | 版本 |
|---|---|
| `com.unity.ugui` | 2.7.0 |
| `com.unity.test-framework` | 1.9.0 |
| `com.unity.ext.nunit`（间接） | 2.1.1 |
| `com.unity.modules.audio` / `imageconversion` / `imgui` / `jsonserialize` / `screencapture` / `ui` | 1.0.0 |

两个工程使用同一套依赖。

## 测试过的系统

- Windows 11
- Windows 打包程序以 1280×720 和 1920×1080 窗口运行过 `-demo`

- WebGL 打包版在 Microsoft Edge（无头模式，软件渲染）里加载过：标题、战斗和暂停画面显示正常，键盘开始、移动、出拳、暂停、重开有效，控制台没有错误

其他浏览器、真实显卡下的性能和声音未测试。

## 可选工具

重新生成音效和字体需要 Python 3（只用标准库，开发时为 3.14）。游玩和打包不需要 Python。
