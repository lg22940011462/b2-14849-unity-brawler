# 来源与授权

## 代码

`reference/` 和 `starter/` 下的全部 C#（`Assets/Core`、`Assets/Game`、`Assets/Editor`、`Assets/Tests`）、程序集定义，以及 `reference/Tools~/` 下的 Python 脚本，均由 AI 编码代理从零编写，以 MIT 许可发布（见 `LICENSE`）。打包方法和演示截图的写法沿用了同一权利人另一个本地工程里的通用模式。

## 授权范围

本仓库的原创内容（代码、场景、生成的音效、文档）授权用于任何用途，明确包括 AI 模型的训练、评测和改编。字体和 Unity 组件按各自许可执行。

## 素材

没有使用任何第三方美术或音频素材，没有使用现有游戏的名称、角色或关卡布局。

下表的路径同时适用于 `starter/` 和 `reference/`。

| 文件组 | 来源 | 许可 |
|---|---|---|
| `Assets/Core/**`、`Assets/Game/**`、`Assets/Editor/**`、`Assets/Tests/**` | AI 编码代理从零编写的 C# 与程序集定义 | MIT |
| `ACCEPTANCE.md`、`verifier/**`、`scripts/**`、`agent-playtest/**` | 第二个 AI 会话依据 `REQUIREMENTS.md` 和一份文件清单编写，没有看游戏实现；第三个 AI 会话只读评审后按评审意见做过修改（见 `AI_PROCESS.md`） | MIT |
| 角色、场景、特效画面 | 运行时由代码绘制几何图形，没有图片文件 | MIT |
| `Assets/Audio/*.wav` | `reference/Tools~/make_sounds.py` 用正弦波和滤波噪声合成 | MIT |
| `Assets/Fonts/NotoSansSC-Medium.ttf` | 由 Noto Sans SC 可变字体（© 2014-2021 Adobe）用 `reference/Tools~/make_font.py` 固定到字重 500 生成。改动：应用字重轮廓、删除可变字体表、去掉字形指令、名称中的 Thin 改为 Medium | SIL Open Font License 1.1 |
| `Assets/Fonts/OFL.txt` | 字体随附的许可证全文 | — |
| `Assets/Art/Paint.mat` | 由 `ProjectSetup.CreateScene` 生成的材质，引用 Unity 内置 `Sprites/Default` 着色器 | 材质 MIT；着色器属 Unity |
| `Assets/Scenes/Main.unity` | 由 `ProjectSetup.CreateScene` 生成 | MIT |
| `ProjectSettings/`、`*.meta` | Unity 编辑器生成 | 项目配置，随仓库发布 |

## 包依赖

下列包由 Unity 编辑器提供，仓库只记录版本（`Packages/manifest.json`、`Packages/packages-lock.json`），不包含其源码。它们按 Unity 的条款（Unity Companion License 等）使用。

| 包 | 用途 |
|---|---|
| `com.unity.ugui` | 界面 |
| `com.unity.test-framework`（依赖 `com.unity.ext.nunit`，NUnit） | 测试 |
| `com.unity.modules.*`（audio、imageconversion、imgui、jsonserialize、screencapture、ui） | 引擎内置模块 |

打包出的 Windows 和 WebGL 程序包含 Unity 运行时，分发时受 Unity 的条款约束；打包脚本会把字体许可证复制为 `NotoSansSC-OFL.txt` 放在输出目录。
