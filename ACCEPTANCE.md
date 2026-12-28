# 验收标准

需求原文见 `REQUIREMENTS.md`。下表每个编号对应一条达标标准，以及判定它的自动测试（方法名或回放文件名）或人工/代理试玩评分项（`agent-playtest/RUBRIC.md` 中的 `RB-` 编号）。

达标规则：
- 列出的自动测试全部通过。参数化测试的每个用例都要通过。“未判定”（Inconclusive）不算通过。
- 列出的 `RB-` 条目拿到该项满分档。
- 往 `Assets/` 里新增任何文件（代码、图片、音频、预制体等，`.meta` 除外）时，要在 `PROVENANCE.md` 的素材表里写明路径、来源和许可，否则 `check:provenance` 不通过。
- `check:` 开头的项由 `node scripts/check.mjs --only <名称>` 判定。

步号从 1 开始：“第 N 步结束时”指第 N 次 `Simulation.Step` 之后读到的状态。

| 需求编号 | 达标标准 | 测试名或 rubric 条目 |
|---|---|---|
| R1.1 | 同一按键序列在 30/60/144 帧及不均匀帧间隔下逐步结果相同；10 分钟累计步数恰为 36000；游戏内每秒约 60 步 | `FrameRate_SameResultStepByStep` `FrameRate_UnevenShortFrames_SameResultStepByStep` `FrameRate_UnevenLongFrames_MatchesStepping` `FrameDriver_NoLostOrExtraSteps_TenMinutes` `FrameDriver_UnevenFrameTimes_StepCountTracksElapsedTime` `FrameDriver_AccumulatesPartialFrames` `FixedStep_60PerSecond_AtDifferentFrameRates` |
| R1.2 | 任何时刻 0≤X≤20000、0≤Z≤3000，行走、闪避都不越界 | `Bounds_PlayerStaysInsideArena` `Invariant_PositionsInBoundsAndWalkSpeeds` |
| R1.3 | 相同场景与按键运行两次，每一步的角色快照和命中记录完全一致 | `SameScenarioSameInput_SameResult` |
| R2.1 | 方向键按住持续生效；四个动作键按住 150 步只触发 1 次，松开再按才再次触发 | `ActionKey_HeldDown_TriggersOnlyOnce` `Window_HeldKeyDoesNotChain` `Restart_ResetsKeyEdgeState` `held-and-opposites` |
| R2.2 | 起手、命中、收招第 7 步后、硬直、闪避中按下的动作键不会在之后生效 | `NoBuffer` `NoBuffer_PressDuringDodge_Ignored` `Window_Step7_Rejected` `PlayerHitstun_KeyWorksOnFirstFreeStep` `chain-k7-rejected` |
| R2.3 | 同一步多键按 闪避 > 抓投 > 重踢 > 轻拳 生效 | `Priority_DodgeGrabKickPunch` `priority` |
| R2.4 | 行走每步 X 60、Z 40；反向键抵消；行走可转向，出招中不能移动或转身 | `Walk_SpeedFacingAndOpposites` `Walk_OppositeKeysCountAsNothing` `Walk_NoMoveOrTurnWhileAttacking` `Walk_FromWalkingCanAttack` `campaign-walk` |
| R3.1 | 朝向一侧 X 差 0 至招式距离（含）且 Z 差≤400 命中；距离+1、背后 1、Z 差 401 打空 | `Reach_InclusiveEdge_BothFacings` `Reach_BehindMisses_SameXHits` `Depth_400Hits_401Misses` `Reach_Jab2Is1200_Jab3Is1300` `Invariant_HitsObeyFacingReachAndDepth` `reach-edge` `depth-edge` `facing-left` |
| R3.2 | 一次出招对同一目标只结算一次；轻拳、重踢可打多人；抓投只抓最近的一人，同距取编号小 | `OneHitPerSwingPerTarget` `OneHitPerSwing_NewSwingHitsAgain` `MultiTarget_OneSwingHitsAllInRange` `Throw_PicksNearestOnly` `Throw_EqualDistance_PicksLowerId` `Throw_IgnoresCloserTargetBehind` `Invariant_OneHitPerSwingPerTarget_ThrowOnlyOne` `heavy-multi` `throw-nearest` |
| R3.3 | 命中段任一步目标处于范围内且可被打中，就在那一步结算 | `LateEntry_TargetBecomingHittableMidActive_IsHit` `Throw_LateEntry_SecondActiveStep_IsHit` `Charge_HitsOnEntry_Damage18_Knockdown_OncePerCharge` `Invariant_EveryTargetInRangeIsHit` |
| R3.4 | 同一步双方命中段互相覆盖时两边都结算，包括双方同时打死 | `Trade_BothSidesHitInSameStep` `Trade_LethalBothWays` |
| R3.5 | 长时间对局中没有任何敌人打中敌人 | `Invariant_EnemiesNeverHitEnemies` |
| R4.1 | 本次出招打空时，收招第 1–6 步按轻拳或重踢都不接招，之前的出招打中过也一样 | `Whiff_CannotChain` `Whiff_Jab2MissAfterJab1Hit_CannotChain` `Whiff_AfterEarlierHit_CannotChain` `whiff-no-chain` |
| R4.2 | 收招第 1、6 步按键转为新招起手第 1 步；第 7 步、起手、命中段按键无效 | `Window_FromJab1_Accepted` `Window_FromJab2_Accepted` `Window_Step7_Rejected` `Window_PressDuringStartupOrActive_Ignored` `jab-chain-k1` `jab-chain-k6` |
| R4.3 | Jab1→Jab2→Jab3、Jab1/Jab2→Heavy 可接；Jab3、Heavy、Throw 不能接；窗口内闪避和抓投无效 | `ComboChain_Jab2AndJab3FramesAndDamageMatchTable` `Finishers_CannotChain` `Window_DodgeAndGrabInvalid` `heavy-cancel` |
| R5.1 | 轻拳硬直 14 步、重踢 20 步；硬直中不能行动，玩家和敌人再次受击都重新计时；受击打断出招 | `Hitstun_Jab14Steps` `Hitstun_Heavy20Steps` `Hitstun_SecondHitRestartsTimer` `EnemyHit_InterruptsPlayerMove` `PlayerHit_InterruptsEnemyAttack` `Invariant_DamageAndReactionMatchTable` |
| R5.2 | 倒地恰 40 步，起身保护恰 30 步，两段都打不中；保护期可行动且出招不取消保护；硬直中、以及倒地 70 步以外的收招中不是无敌；玩家与敌人相同 | `Knockdown_Down40_Protected30` `Knockdown_DownAndProtectedCannotBeHit` `Knockdown_HittableAgainAfterProtection` `PlayerKnockdown_Down40_Protected30_CanActDuringProtection` `Invariant_InvulnerableNeverHit` `knockdown-protection` |
| R5.3 | 闪避 24 步，第 3–12 步无敌（第 2、13 步会被打中）；按住方向或后退，每步 90，方向开始时固定 | `Dodge_InvulnerabilityBoundary` `Dodge_24Steps_90PerStep_InvulnerableSteps3To12` `Dodge_DirectionFixedAtStart` `Dodge_NextActionExactlyAfterStep24` `dodge-movement` |
| R5.4 | 生命到 0 进入 Dead、无敌、留在列表中且不再行动；玩家死亡为失败 | `Death_AtZeroHp_StaysInListAndCannotBeHit` `Campaign_PlayerDies_Defeat_ThenFrozen` `custom-victory` |
| R6.1 | 三种敌人生命、起手/命中/收招、伤害、X 距离与表一致（距离上限内命中，超出打空）；行走每步两轴都不超过表中值，靠近途中至少一轴达到表中值；命中玩家硬直 16 步；靠近并对齐纵深后朝玩家出手 | `EnemyAttack_FramesDamageAndStunMatchTable` `EnemyAttack_ReachMatchesTable` `Enemy_ApproachesAlignsAndAttacksTowardPlayer_AtTableSpeed` `PlayerHitstun_16Steps_NoActionNoMove` `Invariant_EnemyAttacksAlignedAndTowardPlayer` `RB-E1` |
| R6.2 | 任一步起手或命中段的敌人≤2；没有敌人原地不动超过 180 步 | `Invariant_AtMostTwoEnemiesAttacking` `Invariant_NoEnemyStandsStillOver180Steps` `RB-E2` |
| R6.3 | 生命≥70 从不冲撞；低于 70 后 600 步内至少一次（场上有其他敌人时也一样）；起手被打断不算使用过，打断后到下一次起手的间隔短于一次完整冲撞结束后到下一次的间隔（该间隔不足 60 步时按 60 步计）；起手 24、命中 20 步每步 180、收招 40，伤害 18、击倒、距离 700；起手有地面预兆 | `Charge_NeverAtFullHp` `Charge_NotAtExactlyHalf70` `Charge_UsedWithin600StepsAfterDroppingBelowHalf` `Charge_UsedWhileOtherEnemiesAlive` `Charge_InterruptedStartup_DoesNotRestartCooldown` `Charge_Startup24_Active20Moving180_Recovery40` `Charge_HitsOnEntry_Damage18_Knockdown_OncePerCharge` `Invariant_ChargeOnlyByBossBelowHalf` `RB-E3` `RB-P1` |
| R6.4 | 被动敌人 1500 步内不移动不出手，能受击、倒地、死亡 | `Passive_NeverMovesOrAttacks_ButTakesDamageAndDies` |
| R7.1 | 玩家生命 100；三段依次为 3 混混、2 混混+2 壮汉、2 混混+头目 | `Campaign_StartsAsSpecified` `Campaign_FullRun_ThreeDistricts_Victory_ThenFrozen` |
| R7.2 | 清空且 X≥19000 才进入下一段；回到 (1000,1500)，恢复 20 且不超过 100；未清空不能进入 | `District_NotCleared_CannotAdvance` `District_Transition` `Campaign_FullRun_ThreeDistricts_Victory_ThenFrozen` |
| R7.3 | 第三段最后一名敌人死亡的那一步即胜利；胜负后角色与命中记录不再变化 | `Campaign_FullRun_ThreeDistricts_Victory_ThenFrozen` `Campaign_PlayerDies_Defeat_ThenFrozen` `Victory_Custom_WhenAllDead_ThenFrozen` `custom-victory` |
| R7.4 | 战斗中、胜利后、失败后重开都回到初始状态，重放相同按键逐步一致 | `Restart_MidFight_SameInputSameResult` `Restart_AfterDefeat_SameInputSameResult` `Restart_AfterVictory_SameInputSameResult` `Restart_ResetsKeyEdgeState` `Restart_CustomScenario_RestoresEnemies` `RestartGame_ResetsToInitialState` |
| R8.1 | 标题→三段→头目→结算（胜负、总用时、剩余生命）→重开或回标题，全部可达 | `Scene_Loads_ShowsTitle` `StartGame_EntersPlaying_AndSimulationAdvances` `Defeat_ShowsResult_ThenRestart` `RB-T1` `RB-T2` |
| R8.2 | 列出的键位全部生效，画面上有键位说明；Esc 暂停，暂停与结算时 R 重开 | `Pause_FreezesSimulation_AndResumes` `VirtualInput_MovesPlayer` `RB-U2` `RB-P3` |
| R8.3 | 血条、受击闪烁/顿挫、伤害数字、命中音效、冲撞地面预兆、雨夜码头氛围、三段外观区别都能观察到 | `RB-F1` `RB-F2` `RB-F3` `RB-F4` `RB-P1` `RB-U3` |
| R8.4 | 1280×720 与 1920×1080 下中文完整、无重叠、无缺字 | `RB-U1` |
| R8.5 | Windows 与 WebGL 打包成功（日志含 `Build succeeded:`）；运行不需要网络或账号 | `RB-T1` `check:build` |

第 9 节的公开接口由验收程序直接引用：缺少或改名会导致编译错误。另有 `CoreAssembly_HasRequiredName_AndDoesNotReferenceUnityEngine`、`Enums_HaveContractMembersAndValues`、`CustomScenario_InitialStateMatchesArguments`、`StepCount_IncrementsByOnePerStep`、`Move_FramesMatchTable`、`Move_ActsAgainExactlyAtStep15AfterJab1`、`HitEvent_StepIsConsistentAndOrdered`、`Heavy_DoesNotKnockDown` 检查接口、招式时序表和命中事件。`-demo` 模式由 `check:demo` 判定。`check:demo` 只检查退出码和输出文件，看不出自动玩家是否真的在打，所以还要按 `agent-playtest/GUIDE.md` 全程看一遍演示。
