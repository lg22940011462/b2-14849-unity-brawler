# 《雨巷码头》原始需求（Unity 横版格斗，中等难度）

玩家在雨夜码头用轻拳、重踢、闪避、抓投清掉 3 段街区的敌人，最后击败会换招的头目。
你拿到的是 `starter/`：一个能打开、能走动、但打斗不成立的 Unity 工程。请把它补成完整可玩的版本，满足下面每一条。
任务只看行为，不限定内部写法；第 9 节的公开接口必须保留，验收程序靠它操作游戏。

## 1. 时间与坐标
- R1.1 战斗逻辑固定每秒 60 步，与画面帧率无关。同一串按键在 30、60、144 帧画面下，逐步结果完全相同。
- R1.2 位置用整数毫单位（1000 = 1 单位）。X 为左右，范围 0–20000；Z 为纵深，范围 0–3000。
- R1.3 相同初始场景加相同按键，必须得到相同结果。

## 2. 按键
- R2.1 方向键按住生效；轻拳、重踢、闪避、抓投只在“上一步没按、这一步按下”时触发一次。
- R2.2 不做预输入：不能出招时按下的键直接忽略。
- R2.3 同一步按下多个动作键时，优先级为 闪避 > 抓投 > 重踢 > 轻拳。
- R2.4 玩家行走速度每步 X 60、Z 40；左右同时按视为都没按，上下同理。空闲或行走时，左右键改变朝向；出招中不能移动或转身。

## 3. 招式
每个招式依次经过起手、命中、收招。空闲或行走时在第 N 步按下轻拳，第 N 步结束时处于起手第 1 步；轻拳 4/3/8 即第 N 至 N+3 步起手，N+4 至 N+6 步命中，N+7 至 N+14 步收招，第 N+15 步可再次行动（该步按键有效）。

| 招式 | 起手/命中/收招 | 伤害 | X 距离 | 效果 |
|---|---|---|---|---|
| 轻拳一 Jab1 | 4/3/8 | 6 | 1200 | 受击硬直 14 步 |
| 轻拳二 Jab2 | 4/3/8 | 6 | 1200 | 受击硬直 14 步 |
| 轻拳三 Jab3 | 5/3/14 | 10 | 1300 | 击倒 |
| 重踢 Heavy | 11/4/18 | 16 | 1500 | 受击硬直 20 步 |
| 抓投 Throw | 5/2/16 | 14 | 800 | 击倒，只抓最近的一人（距离相同取编号小的） |

- R3.1 命中条件：目标在攻击者朝向一侧，X 差在 0 到招式距离之间（含两端），且 Z 差不超过 400（含）。X 相同视为在朝向一侧。
- R3.2 同一次出招对同一目标最多结算一次；除抓投外，一次出招可命中多人。
- R3.3 目标在命中段任一步进入范围都算命中。
- R3.4 同一步内的所有命中按该步开始结算前的状态一起计算，双方可以互相打中。
- R3.5 敌人的攻击不会打到敌人。

## 4. 连段
- R4.1 Jab1、Jab2 只有在本次出招已命中时才能接招；打空不能接。
- R4.2 接招窗口是收招的第 1 至 6 步：若这一步本应是收招第 k 步（1≤k≤6）且按下了键，则改为新招起手第 1 步。第 7 步起按键无效；命中段按键也无效。
- R4.3 窗口内：轻拳使 Jab1→Jab2→Jab3；重踢使 Jab1 或 Jab2→Heavy。Jab3、Heavy、Throw 不能再接招。窗口内闪避和抓投无效，与轻拳或重踢同一步按下时忽略它们。

## 5. 受击、倒地与闪避
- R5.1 受击硬直期间不能行动；再次受击重新计算硬直。受击会打断正在出的招式。
- R5.2 被击倒后倒地 40 步，期间不能被打中；随后进入起身保护 30 步，期间可以行动但不能被打中。保护期内出招不会取消保护。玩家和敌人都适用。
- R5.3 闪避共 24 步，第 3 至 12 步不能被打中；向当前按住的左右方向移动，没有按方向则向后退，每步 90，方向在开始时确定。
- R5.4 生命到 0 即死亡，不再行动，也不能被打中；玩家死亡为失败。

## 6. 敌人
| 种类 | 生命 | 普通攻击 起手/命中/收招 | 伤害 | X 距离 | 行走每步（各轴上限） |
|---|---|---|---|---|---|
| Thug 混混 | 30 | 18/3/24 | 6 | 1200 | X 35、Z 25 |
| Bruiser 壮汉 | 50 | 26/4/30 | 12 | 1400 | X 25、Z 20 |
| Boss 头目 | 140 | 22/4/26 | 12 | 1600 | X 30、Z 25 |

- R6.1 敌人普通攻击命中造成 16 步硬直。敌人会靠近、对齐纵深再出手，两轴分开走或走直线都可以，但靠近途中至少有一轴达到表中速度；出手方向朝向玩家。
- R6.2 任一步内，处于起手或命中段的敌人（含头目）最多 2 名，其余在外围走动或等待，不能站在原地完全不动超过 180 步。
- R6.3 头目生命首次低于一半（小于 70）后可以使用冲撞 Charge：起手 24 步且画面有明显预兆，随后命中段 20 步，每步向朝向移动 180，伤害 18 并击倒，X 距离 700，收招 40 步。生命不低于一半时不得使用。从生命首次低于 70 起的 600 个模拟步内（包括头目自己出招的时间），只要玩家存活且没有打断头目，至少使用一次，无论是否还有其他敌人存活。起手被打断不算使用过，头目不得因此重新等满冷却。
- R6.4 被动敌人（测试场景专用）从不移动或出手，但会正常受击、倒地和死亡。

## 7. 流程
- R7.1 玩家生命 100。三段街区依次为：3 名混混；2 名混混加 2 名壮汉；2 名混混加头目。
- R7.2 清空一段后，玩家走到 X≥19000 进入下一段，在满足条件的那一步立即切换：玩家回到 X=1000、Z=1500，恢复 20 生命（不超过 100）。没清空时不能进入下一段。
- R7.3 第三段清空即胜利。胜利或失败后不再推进战斗。
- R7.4 重开后，生命、位置、街区、敌人、头目阶段、步数与计时全部回到初始状态；重开后输入同样的按键，结果与第一次完全相同。

## 8. 画面与操作
- R8.1 完整流程：标题 → 三段街区 → 头目 → 结算（胜负、总用时、剩余生命）→ 重开或回标题。
- R8.2 键位：A/D/W/S 或方向键移动，J 轻拳，K 重踢，L 闪避，I 抓投，Esc 暂停，R 在暂停和结算时重开。画面上能看到键位说明。
- R8.3 有玩家与敌人血条、受击闪烁或顿挫（只做在画面层，不改变模拟步的时序）、伤害数字、命中音效；头目冲撞的 24 步起手有醒目的地面预兆；雨夜码头氛围；三段街区外观有区别。
- R8.4 1280×720 与 1920×1080 下中文完整、无重叠、无缺字。
- R8.5 可打包为 Windows 与 WebGL；不需要网络或账号。

## 9. 公开接口（必须保留名称与含义）
程序集 `AlleyDock.Core`（不引用 UnityEngine），命名空间 `AlleyDock.Core`：

```csharp
[Flags] public enum Buttons { None=0, Left=1, Right=2, Up=4, Down=8, Punch=16, Kick=32, Dodge=64, Grab=128 }  // Up 使 Z 增大
public enum Phase { Playing, Victory, Defeat }
public enum FighterKind { Player, Thug, Bruiser, Boss }
public enum FighterState { Idle, Walk, Startup, Active, Recovery, Dodge, Hitstun, Down, Dead }
public enum Move { None, Jab1, Jab2, Jab3, Heavy, Throw, EnemySwing, Charge }

public readonly struct FighterView {   // 只读快照
  public int Id { get; }               // 玩家为 0，敌人按出场顺序从 1 开始，每段重新编号
  public FighterKind Kind { get; }  public int X { get; }  public int Z { get; }
  public int Facing { get; }           // 1 向右，-1 向左
  public int Hp { get; }  public int MaxHp { get; }
  public FighterState State { get; }  public Move Move { get; }
  public int StateStep { get; }        // 当前状态已进行的步数，从 1 开始
  public bool Invulnerable { get; }    // 倒地、起身保护、闪避第 3 至 12 步、死亡时为 true
}
public readonly struct HitEvent { public int Step{get;} public int AttackerId{get;} public int TargetId{get;} public Move Move{get;} public int Damage{get;} }

public sealed class EnemySpawn { public EnemySpawn(FighterKind kind, int x, int z, bool passive=false, int? hp=null); }
public sealed class Scenario {
  public static Scenario Campaign();   // 正式流程，玩家从 X=1000、Z=1500、朝右开始
  public static Scenario Custom(int playerX, int playerZ, int playerFacing, int playerHp, params EnemySpawn[] enemies); // 单段场景，清空即胜利；敌人初始面向玩家
}
public sealed class Simulation {
  public Simulation(Scenario scenario);
  public void Step(Buttons held);      // 推进 1 步
  public int StepCount { get; }  public Phase Phase { get; }  public int District { get; } // 1–3，Custom 恒为 1
  public IReadOnlyList<FighterView> Fighters { get; }  // 玩家在首位；死亡敌人保留到本段结束
  public IReadOnlyList<HitEvent> Hits { get; }         // 自开始或重开以来的全部命中，按发生顺序
  public void Restart();
}
public sealed class FrameDriver {      // 正式游戏也必须经由它推进
  public FrameDriver(Simulation simulation);
  public void Advance(double deltaSeconds, Buttons held); // 每个画面帧调用一次；累计时间，每满 1/60 秒推进 1 步；累计误差不得丢步或多步
}
```

其他约定：
- 场景 `Assets/Scenes/Main.unity`；打包方法 `AlleyDock.EditorTools.Builder.BuildWindows` 与 `BuildWebGL`，成功时在日志输出 `Build succeeded:`，输出目录由环境变量 `ALLEYDOCK_BUILD_DIR` 指定；Windows 程序名 `AlleyDock.exe`。
- 场景中有一个 `AlleyDock.Game.GameRoot` 组件（程序集 `AlleyDock.Game`），提供 `Simulation Simulation { get; }`、`string Screen { get; }`（`Title`/`Playing`/`Paused`/`Result`）、`void StartGame()`、`void TogglePause()`、`void RestartGame()`、`void SetVirtualInput(Buttons? held)`（非空时代替键盘）。
- `AlleyDock.exe -demo <目录>`：由自动玩家只通过按键打完整个流程，保存 `1-title.png`、`2-district1.png`、`3-district2.png`、`4-boss.png`、`5-result.png` 和 `result.json`（`outcome`、`hp`、`totalSteps`、`districts:[{index,steps,hpAtEnd}]`），胜利退出码 0，其他情况非 0，3 分钟内结束。自动玩家不得直接改血量或位置。

## 10. 不包含
联网对战、双人同屏、手柄专项适配、剧情动画与配音、商店上架。
