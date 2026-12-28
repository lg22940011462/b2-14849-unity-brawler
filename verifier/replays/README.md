# 回放格式

每个 `*.json` 是一条数据驱动用例，由 EditMode 测试 `ReplayTests.Replay` 执行（用例名 `Replay_<id>`）。

- `scenario`：`{"campaign": true}`，或 `{"player": {x,z,facing,hp}, "enemies": [{kind,x,z,passive,hp}]}`。
- `steps`：总步数。步号从 1 开始，第 N 步即第 N 次 `Simulation.Step`。
- `input`：`"步号": "按键"`。从该步起一直按住，直到下一个条目。按键写 `Buttons` 枚举名，可用逗号组合，如 `"Dodge, Right"`。
- `expect.at`：某一步结束时应成立的事实；带 `id` 的检查角色字段，否则检查 `phase` / `district`。
- `expect.hits`：整段回放的全部命中（按顺序，一条不多一条不少）。

每条回放还会经 `FrameDriver` 以 60、144、97 帧重放并比对最终结果。
