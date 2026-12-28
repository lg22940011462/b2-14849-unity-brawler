using System;
using System.Collections.Generic;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>
    /// 长时间对局中逐步核对规则。对局来源：多种自动玩家打正式流程、站着不动、多敌人混战。
    /// 敌人 AI 的选择是自由的，这里只检查它们必须遵守的约束。
    /// </summary>
    public class InvariantTests
    {
        private static Dictionary<string, List<string>> _violations;
        private static string _runInfo;

        private static void AssertNone(string category)
        {
            if (_violations == null) Collect();
            List<string> list;
            if (_violations.TryGetValue(category, out list))
                Assert.Fail(list.Count + " 处违反（最多显示 5 处）：\n" + string.Join("\n", list.Take(5)) + "\n" + _runInfo);
        }

        [Test] public void Invariant_AtMostTwoEnemiesAttacking() { AssertNone("two"); }
        [Test] public void Invariant_NoEnemyStandsStillOver180Steps() { AssertNone("still"); }
        [Test] public void Invariant_HitsObeyFacingReachAndDepth() { AssertNone("geometry"); }
        [Test] public void Invariant_EveryTargetInRangeIsHit() { AssertNone("missed"); }
        [Test] public void Invariant_OneHitPerSwingPerTarget_ThrowOnlyOne() { AssertNone("once"); }
        [Test] public void Invariant_EnemiesNeverHitEnemies() { AssertNone("friendly"); }
        [Test] public void Invariant_InvulnerableNeverHit() { AssertNone("invulnerable"); }
        [Test] public void Invariant_DamageAndReactionMatchTable() { AssertNone("effect"); }
        [Test] public void Invariant_EnemyAttacksAlignedAndTowardPlayer() { AssertNone("aim"); }
        [Test] public void Invariant_ChargeOnlyByBossBelowHalf() { AssertNone("charge"); }
        [Test] public void Invariant_PositionsInBoundsAndWalkSpeeds() { AssertNone("bounds"); }

        private static EnemySpawn E(FighterKind k, int x, int z, int? hp = null)
        {
            return new EnemySpawn(k, x, z, false, hp);
        }

        private static Scenario Crowd(int bossHp, int playerHp)
        {
            return Scenario.Custom(10000, 1500, 1, playerHp,
                E(FighterKind.Thug, 11000, 1500), E(FighterKind.Thug, 9000, 1500), E(FighterKind.Thug, 12000, 200),
                E(FighterKind.Thug, 7000, 2800), E(FighterKind.Bruiser, 13000, 1400), E(FighterKind.Bruiser, 6000, 1600),
                E(FighterKind.Bruiser, 10500, 3000), E(FighterKind.Boss, 15000, 1500, bossHp));
        }

        private static void Collect()
        {
            var v = new Dictionary<string, List<string>>();
            var info = new List<string>();
            for (int variant = 0; variant < 8; variant++)
            {
                var bot = new Bot(variant);
                Play("正式流程 bot" + variant, new Simulation(Scenario.Campaign()), (s, i) => bot.Decide(s), 12000, v, info);
            }
            Play("正式流程 站立", new Simulation(Scenario.Campaign()), (s, i) => Buttons.None, 6000, v, info);
            Play("混战 站立", new Simulation(Crowd(140, 100000)), (s, i) => Buttons.None, 3600, v, info);
            Play("混战 站立 残血头目", new Simulation(Crowd(60, 100000)), (s, i) => Buttons.None, 3600, v, info);
            Play("混战 绕圈", new Simulation(Crowd(60, 100000)), (s, i) =>
                new[] { Buttons.Right, Buttons.Up, Buttons.Left, Buttons.Down }[i / 90 % 4], 3600, v, info);
            Play("混战 靠墙", new Simulation(Crowd(60, 100000)), (s, i) => i < 250 ? Buttons.Left | Buttons.Down : Buttons.None, 3600, v, info);
            for (int variant = 0; variant < 3; variant++)
            {
                var bot = new Bot(100 + variant);
                Play("混战 bot" + variant, new Simulation(Crowd(100, 100000)), (s, i) => bot.Decide(s), 5000, v, info);
            }
            try
            {
                var win = Scripts.Victory();
                Play("通关脚本", new Simulation(Scenario.Campaign()), (s, i) => i < win.Count ? win[i] : Buttons.None, win.Count, v, info);
            }
            catch (InconclusiveException) { }
            _runInfo = "对局：" + string.Join("，", info);
            _violations = v;
        }

        private sealed class Track
        {
            public readonly HashSet<int> SwingTargets = new HashSet<int>();
            public int Still;
            public int DownAt = -100000;
            /// <summary>判断无敌标志是否多余用的倒地时刻；玩家的跨街区保留。</summary>
            public int GuardFrom = -100000;
        }

        private static void Play(string name, Simulation sim, Func<Simulation, int, Buttons> input, int steps,
            Dictionary<string, List<string>> violations, List<string> info)
        {
            var tracks = new Dictionary<int, Track>();
            var prev = sim.Fighters.ToDictionary(f => f.Id);
            int district = sim.District;
            int lastHitStep = int.MinValue;
            int i = 0;
            for (; i < steps && sim.Phase == Phase.Playing; i++)
            {
                int before = sim.Hits.Count;
                sim.Step(input(sim, i));
                var cur = sim.Fighters.ToDictionary(f => f.Id);
                Action<string, string> bad = (cat, msg) =>
                {
                    List<string> l;
                    if (!violations.TryGetValue(cat, out l)) violations[cat] = l = new List<string>();
                    if (l.Count < 20) l.Add("[" + name + " 步 " + (i + 1) + "] " + msg);
                };
                if (sim.District != district)
                {
                    district = sim.District;
                    // 起身保护是否带进下一段需求没有规定，不能把带过去的保护判为多余
                    int guard = tracks.ContainsKey(0) ? tracks[0].GuardFrom : -100000;
                    tracks.Clear();
                    tracks[0] = new Track { GuardFrom = guard };
                    prev = cur;
                    continue;
                }
                foreach (var id in cur.Keys)
                    if (!tracks.ContainsKey(id)) tracks[id] = new Track();

                // 新的出招开始
                foreach (var f in cur.Values)
                {
                    FighterView p;
                    if (!prev.TryGetValue(f.Id, out p)) continue;
                    bool newSwing = (f.State == FighterState.Startup && f.StateStep == 1) || (f.Move != Move.None && f.Move != p.Move);
                    if (newSwing) tracks[f.Id].SwingTargets.Clear();
                }

                var damage = new Dictionary<int, int>();
                var moves = new Dictionary<int, List<Move>>();
                for (int h = before; h < sim.Hits.Count; h++)
                {
                    var hit = sim.Hits[h];
                    if (hit.Step < lastHitStep) bad("effect", "Hits 未按发生顺序排列");
                    lastHitStep = hit.Step;
                    string tag = hit.AttackerId + "->" + hit.TargetId + " " + hit.Move;
                    if (!cur.ContainsKey(hit.AttackerId) || !cur.ContainsKey(hit.TargetId) || !prev.ContainsKey(hit.TargetId))
                    {
                        bad("effect", "命中事件引用了不存在的角色 " + tag);
                        continue;
                    }
                    if ((hit.AttackerId == 0) == (hit.TargetId == 0)) bad("friendly", "敌人打到敌人或自己打自己 " + tag);
                    FighterView a0 = prev[hit.AttackerId], a1 = cur[hit.AttackerId], t0 = prev[hit.TargetId], t1 = cur[hit.TargetId];
                    var attackerMove = a1.Move != Move.None ? a1.Move : a0.Move;
                    if (attackerMove != hit.Move && a0.Move != hit.Move) bad("effect", "命中事件招式与攻击者不符 " + tag + " / " + attackerMove);
                    if (hit.Move == Move.None) continue;
                    int reach = Rules.Reach(hit.Move, a0.Kind);
                    if (!InReach(a0, t0, reach) && !InReach(a1, t1, reach) && !InReach(a0, t1, reach) && !InReach(a1, t0, reach))
                        bad("geometry", tag + " 相对距离 " + (t1.X - a1.X) * a1.Facing + " Z 差 " + (t1.Z - a1.Z) + "（上限 " + reach + "/400）");
                    if (t0.State == FighterState.Dead) bad("invulnerable", "打中死亡角色 " + tag);
                    if (t0.State == FighterState.Down) bad("invulnerable", "打中倒地角色 " + tag);
                    if (t0.State == FighterState.Dodge && t0.StateStep >= 2 && t0.StateStep <= 11) bad("invulnerable", "打中闪避第 " + (t0.StateStep + 1) + " 步的角色 " + tag);
                    int since = (i + 1) - tracks[hit.TargetId].DownAt;
                    if (since > 0 && since < 70) bad("invulnerable", "击倒后第 " + since + " 步（倒地/起身保护内）被打中 " + tag);
                    var track = tracks[hit.AttackerId];
                    if (!track.SwingTargets.Add(hit.TargetId)) bad("once", "同一次出招重复结算 " + tag);
                    if (hit.Move == Move.Throw && track.SwingTargets.Count > 1) bad("once", "抓投抓了多人 " + tag);
                    int table = Rules.Damage(hit.Move, a0.Kind);
                    if (hit.Damage != table && !(t1.State == FighterState.Dead && hit.Damage > 0 && hit.Damage < table))
                        bad("effect", tag + " 伤害 " + hit.Damage + "，应为 " + table);
                    if (!damage.ContainsKey(hit.TargetId)) { damage[hit.TargetId] = 0; moves[hit.TargetId] = new List<Move>(); }
                    damage[hit.TargetId] += hit.Damage;
                    moves[hit.TargetId].Add(hit.Move);
                }

                foreach (var f in cur.Values)
                {
                    FighterView p;
                    if (!prev.TryGetValue(f.Id, out p)) continue;
                    var tr = tracks[f.Id];
                    int dmg;
                    if (damage.TryGetValue(f.Id, out dmg))
                    {
                        if (f.Hp != p.Hp - dmg && !(f.Hp == 0 && p.Hp <= dmg)) bad("effect", "角色 " + f.Id + " 生命 " + p.Hp + " 受 " + dmg + " 后为 " + f.Hp);
                        bool anyKnock = moves[f.Id].Any(Rules.Knockdown), anyStun = moves[f.Id].Any(m => !Rules.Knockdown(m));
                        if (p.Hp - dmg <= 0)
                        {
                            if (f.State != FighterState.Dead) bad("effect", "角色 " + f.Id + " 生命到 0 未死亡");
                        }
                        else if (anyKnock && !anyStun && f.State != FighterState.Down) bad("effect", "角色 " + f.Id + " 应被击倒，实为 " + f.State);
                        else if (anyStun && !anyKnock && f.State != FighterState.Hitstun) bad("effect", "角色 " + f.Id + " 应受击硬直，实为 " + f.State);
                        else if (f.State != FighterState.Down && f.State != FighterState.Hitstun) bad("effect", "角色 " + f.Id + " 受击后状态 " + f.State);
                    }
                    else if (f.Hp != p.Hp) bad("effect", "角色 " + f.Id + " 没有命中事件但生命从 " + p.Hp + " 变为 " + f.Hp);
                    if (damage.ContainsKey(f.Id) && f.State == FighterState.Hitstun && f.StateStep != 1)
                        bad("effect", "角色 " + f.Id + " 再次受击没有重新计算硬直（第 " + f.StateStep + " 步）");
                    if (f.State == FighterState.Down && p.State != FighterState.Down) tr.DownAt = tr.GuardFrom = i + 1;
                    // 倒地后 40 + 30 步之外的收招、以及硬直中，都没有无敌的来源
                    if (f.Invulnerable && (f.State == FighterState.Hitstun ||
                        (f.State == FighterState.Recovery && (i + 1) - tr.GuardFrom >= 70)))
                        bad("invulnerable", "角色 " + f.Id + " 在 " + f.State + " 中不应为无敌");
                    if (p.State == FighterState.Dead && f.State != FighterState.Dead) bad("effect", "角色 " + f.Id + " 死而复生");

                    if (f.X < 0 || f.X > 20000 || f.Z < 0 || f.Z > 3000) bad("bounds", "角色 " + f.Id + " 出界 (" + f.X + "," + f.Z + ")");
                    if (f.State == FighterState.Walk || (f.Kind != FighterKind.Player && f.State == FighterState.Idle))
                    {
                        if (Math.Abs(f.X - p.X) > Rules.SpeedX(f.Kind) || Math.Abs(f.Z - p.Z) > Rules.SpeedZ(f.Kind))
                            bad("bounds", f.Kind + " " + f.Id + " 行走超速 dx=" + (f.X - p.X) + " dz=" + (f.Z - p.Z));
                    }

                    if (f.Kind != FighterKind.Player)
                    {
                        bool standing = (f.State == FighterState.Idle || f.State == FighterState.Walk) && f.X == p.X && f.Z == p.Z;
                        tr.Still = standing ? tr.Still + 1 : 0;
                        if (tr.Still == 181) bad("still", f.Kind + " " + f.Id + " 在 (" + f.X + "," + f.Z + ") 原地超过 180 步");

                        if (f.State == FighterState.Startup && f.StateStep == 1)
                        {
                            FighterView me = cur[0], me0 = prev[0];
                            bool toward = f.X == me.X || f.Facing == Math.Sign(me.X - f.X) || f.Facing == Math.Sign(me0.X - f.X);
                            if (!toward) bad("aim", f.Kind + " " + f.Id + " 出手方向背向玩家");
                            if (f.Move == Move.EnemySwing && Math.Abs(f.Z - me.Z) > 400 && Math.Abs(f.Z - me0.Z) > 400)
                                bad("aim", f.Kind + " " + f.Id + " 未对齐纵深就出手，Z 差 " + Math.Abs(f.Z - me.Z));
                            if (f.Move == Move.Charge && f.Hp >= 70) bad("charge", "头目生命 " + f.Hp + " 时使用了冲撞");
                        }
                        if (f.Move == Move.Charge && f.Kind != FighterKind.Boss) bad("charge", f.Kind + " 使用了冲撞");
                        if (Rules.IsAttacking(f.State) && f.Move != Move.EnemySwing && f.Move != Move.Charge) bad("effect", "敌人使用了玩家招式 " + f.Move);
                    }
                }

                int attackers = cur.Values.Count(f => f.Kind != FighterKind.Player && (f.State == FighterState.Startup || f.State == FighterState.Active));
                if (attackers > 2) bad("two", attackers + " 名敌人同时处于起手或命中段");

                // 处于命中段的攻击者，范围内且整步都可被打中的目标必须已经结算过
                foreach (var a in cur.Values)
                {
                    if (a.State != FighterState.Active || a.Move == Move.None || !prev.ContainsKey(a.Id)) continue;
                    var a0 = prev[a.Id];
                    var hitSet = tracks[a.Id].SwingTargets;
                    int reach = Rules.Reach(a.Move, a.Kind);
                    var eligible = cur.Values.Where(t => (t.Kind == FighterKind.Player) != (a.Kind == FighterKind.Player)
                        && prev.ContainsKey(t.Id) && !t.Invulnerable && !prev[t.Id].Invulnerable
                        && InReach(a, t, reach) && InReach(a0, prev[t.Id], reach)).ToList();
                    if (a.Move == Move.Throw)
                    {
                        if (hitSet.Count == 0 && eligible.Count > 0) bad("missed", "抓投范围内有目标却没有抓到");
                    }
                    else
                        foreach (var t in eligible)
                            if (!hitSet.Contains(t.Id))
                                bad("missed", a.Id + " 的 " + a.Move + " 应打中 " + t.Id + "（距离 " + (t.X - a.X) * a.Facing + " Z 差 " + (t.Z - a.Z) + "）");
                }
                prev = cur;
            }
            info.Add(name + "=" + i + "步/" + sim.Phase + "/街区" + sim.District);
        }

        private static bool InReach(FighterView a, FighterView t, int reach)
        {
            int rel = (t.X - a.X) * a.Facing;
            return rel >= 0 && rel <= reach && Math.Abs(t.Z - a.Z) <= 400;
        }
    }
}
