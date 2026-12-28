# 雨巷码头

雨夜码头上的横版格斗游戏。用轻拳、重踢、闪避和抓投清掉三段街区的敌人，最后击败会换招的头目。

仓库里有两个 Unity 工程：

| 目录 | 内容 |
|---|---|
| `reference/` | 完整游戏，满足 `REQUIREMENTS.md` 的全部条目 |
| `starter/` | 起始工程：能打开、能走动、有画面和血条，打斗还不成立，供补全练习 |

## 只想玩（不需要 Unity）

打包好的版本不需要安装 Unity，也不需要网络或账号。Windows 打包版见本仓库的 Releases 页面，也可以按下面「打包」一节的命令自己生成；网页版按该节命令生成。

- **Windows**：打开下载解压或打包输出的目录，运行 `AlleyDock.exe`。要分发给别人时把整个目录一起给，不要只拷 exe。
- **WebGL**：网页版需要经由静态文件服务器打开，直接双击 `index.html` 不行。例如在输出目录里运行 `python -m http.server 8000`，再用浏览器访问 `http://localhost:8000`。

AI 代理的试玩记录（8 局、带截图和评分）见 `agent-playtest/PLAYTEST_REPORT.md`。

## 操作

| 按键 | 作用 |
|---|---|
| A D W S 或方向键 | 移动（左右，和向远处/近处） |
| J | 轻拳 |
| K | 重踢 |
| L | 闪避 |
| I | 抓投 |
| Esc | 暂停 / 继续 |
| R | 暂停或结算时重开 |
| 回车 / 空格 | 标题画面开始游戏 |

打法要点：

- 轻拳打中后，在收招刚开始时再按轻拳接第二、第三拳；第三拳击倒。第一、二拳后按重踢接重踢。打空不能连。
- 敌人只有和你纵深相近时才打得到你，你打他们也一样。脚下的圈有助于对齐。
- 头目生命低于一半后会冲撞。起手时地面出现红色区域，换个纵深躲开。
- 清空一段街区后走到右端进入下一段，回复 20 生命。

## 用 Unity 打开

1. 安装 Unity **6000.7.1f1**（见 `ENVIRONMENT.md`）。
2. 在 Unity Hub 里「Add project from disk」，选择 `reference/` 或 `starter/`。
3. 打开 `Assets/Scenes/Main.unity`，点 Play。

## 打包

编辑器菜单：`AlleyDock → 打包 Windows` 或 `打包 WebGL`，输出到工程内的 `Builds/`。

命令行（PowerShell，在仓库根目录；`<Unity>` 换成 `Unity.exe` 的路径）：

```powershell
$env:ALLEYDOCK_BUILD_DIR = "$PWD\Builds\Windows"
& <Unity> -batchmode -quit -projectPath reference -buildTarget Win64 `
  -executeMethod AlleyDock.EditorTools.Builder.BuildWindows -logFile build-windows.log | Out-Null

$env:ALLEYDOCK_BUILD_DIR = "$PWD\Builds\WebGL"
& <Unity> -batchmode -quit -projectPath reference -buildTarget WebGL `
  -executeMethod AlleyDock.EditorTools.Builder.BuildWebGL -logFile build-webgl.log | Out-Null
```

命令末尾的 `| Out-Null` 让 PowerShell 等 Unity 退出后再执行下一条。成功时日志里有 `Build succeeded:`。

## 自动演示

```powershell
.\AlleyDock.exe -demo demo-output -screen-width 1280 -screen-height 720 -screen-fullscreen 0 | Out-Null
```

自动玩家只通过按键打完全程，在指定目录保存 `1-title.png`、`2-district1.png`、`3-district2.png`、`4-boss.png`、`5-result.png` 和 `result.json`。胜利时退出码为 0，失败或超时为非 0。

## 测试

`reference/` 带 EditMode（战斗规则）和 PlayMode（界面流程）测试：

```powershell
& <Unity> -batchmode -projectPath reference -runTests -testPlatform EditMode -testResults edit.xml -logFile edit.log | Out-Null
& <Unity> -batchmode -projectPath reference -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log | Out-Null
```

`-runTests` 不要和 `-quit` 一起用。

## 代码结构

| 位置 | 内容 |
|---|---|
| `Assets/Core/` | 战斗规则，纯 C#，不引用 UnityEngine；公开接口见 `REQUIREMENTS.md` 第 9 节 |
| `Assets/Game/` | 总控、角色与场景绘制、界面、声音、自动玩家 |
| `Assets/Editor/` | 打包与场景生成 |
| `reference/Tools~/` | 合成音效和生成字体的脚本（只用 Python 标准库） |

许可见 `LICENSE`，素材来源见 `PROVENANCE.md`。
