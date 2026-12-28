using System;
using System.Collections.Generic;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>三段街区、胜负与重开（R7、R8.1 的逻辑部分）。</summary>
    public class FlowTests
    {
        internal static void AssertFrozen(Simulation sim)
        {
            var phase = sim.Phase;
            int district = sim.District;
            var fighters = Snap.Fighters(sim);
            var hits = Snap.Hits(sim);
            var rng = new Random(7);
            for (int i = 0; i < 300; i++)
            {
                sim.Step(i % 3 == 0 ? Buttons.None : (Buttons)rng.Next(256));
                Assert.AreEqual(phase, sim.Phase);
                Assert.AreEqual(district, sim.District);
                Assert.AreEqual(fighters, Snap.Fighters(sim), "胜负已定后不应再推进战斗");
                Assert.AreEqual(hits, Snap.Hits(sim));
            }
        }

        private static void AssertDistrict(Simulation sim, int district)
        {
            var kinds = district == 1 ? new[] { FighterKind.Thug, FighterKind.Thug, FighterKind.Thug }
                : district == 2 ? new[] { FighterKind.Thug, FighterKind.Thug, FighterKind.Bruiser, FighterKind.Bruiser }
                : new[] { FighterKind.Thug, FighterKind.Thug, FighterKind.Boss };
            var enemies = sim.Fighters.Skip(1).ToList();
            CollectionAssert.AreEquivalent(kinds, enemies.Select(f => f.Kind).ToArray(), "第 " + district + " 段敌人");
            CollectionAssert.AreEqual(Enumerable.Range(1, kinds.Length).ToArray(), enemies.Select(f => f.Id).OrderBy(i => i).ToArray(), "每段重新从 1 编号");
            foreach (var e in enemies)
            {
                Assert.AreEqual(Rules.MaxHp(e.Kind), e.Hp);
                Assert.AreEqual(Rules.MaxHp(e.Kind), e.MaxHp);
            }
            Assert.AreEqual(FighterKind.Player, sim.Fighters[0].Kind);
        }

        [Test]
        public void District_NotCleared_CannotAdvance()
        {
            var sim = new Simulation(Scenario.Campaign());
            int reached = 0;
            for (int i = 0; i < 2000 && sim.Phase == Phase.Playing && reached < 120; i++)
            {
                sim.Step(Buttons.Right);
                Assert.AreEqual(1, sim.District, "敌人未清空不能进入下一段");
                if (sim.Fighters[0].X >= 19000) reached++;
            }
            if (reached == 0) Assert.Inconclusive("玩家没能带着活敌人走到 X≥19000");
        }

        [TestCase(1, 80, 60, TestName = "District_Transition_Heals20")]
        [TestCase(81, 100, 100, TestName = "District_Transition_HealCappedAt100")]
        public void District_Transition(int minHp, int maxHp, int idleUntil)
        {
            var sim = Scripts.Replay(Scripts.ClearDistrict1(minHp, maxHp, idleUntil));
            for (int i = 0; i < 120 && sim.Fighters[0].State != FighterState.Idle && sim.Fighters[0].State != FighterState.Walk; i++)
                sim.Step(Buttons.None);
            for (int i = 0; i < 600 && sim.Fighters[0].X < 18940; i++) sim.Step(Buttons.Right);
            Assert.That(sim.Fighters[0].X, Is.InRange(18940, 18999));
            Assert.AreEqual(1, sim.District, "X 小于 19000 时不应切换");
            var deadIds = sim.Fighters.Skip(1).Count(f => f.State == FighterState.Dead);
            Assert.AreEqual(3, deadIds, "死亡敌人保留到本段结束");
            int hp = sim.Fighters[0].Hp, hits = sim.Hits.Count, steps = sim.StepCount;
            sim.Step(Buttons.Right);
            if (sim.District == 1) sim.Step(Buttons.None);
            Assert.AreEqual(2, sim.District, "清空后走到 X≥19000 应进入下一段");
            var p = sim.Fighters[0];
            Assert.AreEqual(1000, p.X);
            Assert.AreEqual(1500, p.Z);
            Assert.AreEqual(Math.Min(100, hp + 20), p.Hp, "进入下一段恢复 20，不超过 100");
            Assert.AreEqual(hits, sim.Hits.Count, "Hits 保留自开始以来的全部命中");
            Assert.That(sim.StepCount - steps, Is.InRange(1, 2));
            AssertDistrict(sim, 2);
        }

        [Test]
        public void Campaign_FullRun_ThreeDistricts_Victory_ThenFrozen()
        {
            var script = Scripts.Victory();
            var sim = new Simulation(Scenario.Campaign());
            var prev = sim.Fighters.ToList();
            int district = 1;
            AssertDistrict(sim, 1);
            foreach (var b in script)
            {
                int hitsBefore = sim.Hits.Count;
                sim.Step(b);
                var alivePrev = prev.Skip(1).Where(f => f.State != FighterState.Dead).ToList();
                if (sim.District != district)
                {
                    Assert.AreEqual(district + 1, sim.District);
                    if (alivePrev.Count > 0)
                    {
                        int dealt = sim.Hits.Skip(hitsBefore).Where(h => h.AttackerId == 0).Sum(h => h.Damage);
                        Assert.GreaterOrEqual(dealt, alivePrev.Sum(f => f.Hp), "敌人未清空就切换了街区");
                    }
                    district = sim.District;
                    var p = sim.Fighters[0];
                    Assert.That(p.X, Is.InRange(940, 1060));
                    Assert.That(p.Z, Is.InRange(1460, 1540));
                    Assert.AreEqual(Math.Min(100, prev[0].Hp + 20), p.Hp);
                    AssertDistrict(sim, district);
                }
                else
                {
                    Assert.AreEqual(prev.Count, sim.Fighters.Count, "死亡敌人应保留到本段结束");
                }
                bool allDead = sim.Fighters.Skip(1).All(f => f.State == FighterState.Dead);
                Assert.AreEqual(sim.District == 3 && allDead, sim.Phase == Phase.Victory, "第三段清空即胜利，之前不得胜利（步 " + sim.StepCount + "）");
                prev = sim.Fighters.ToList();
            }
            Assert.AreEqual(3, sim.District);
            Assert.AreEqual(Phase.Victory, sim.Phase);
            AssertFrozen(sim);
        }

        [Test]
        public void Campaign_PlayerDies_Defeat_ThenFrozen()
        {
            var sim = new Simulation(Scenario.Campaign());
            for (int i = 0; i < 30000 && sim.Phase == Phase.Playing; i++) sim.Step(Buttons.None);
            Assert.AreEqual(Phase.Defeat, sim.Phase, "站着不动最终应失败");
            var p = sim.Fighters[0];
            Assert.LessOrEqual(p.Hp, 0);
            Assert.AreEqual(FighterState.Dead, p.State);
            Assert.IsTrue(p.Invulnerable);
            AssertFrozen(sim);
        }

        // ---------- 重开 ----------

        private static void AssertRestartEquals(List<Buttons> script)
        {
            var fresh = new Simulation(Scenario.Campaign());
            var sim = new Simulation(Scenario.Campaign());
            var trace = new List<string>(script.Count);
            foreach (var b in script)
            {
                sim.Step(b);
                trace.Add(Snap.All(sim) + Snap.Hits(sim).Length);
            }
            var hits = Snap.Hits(sim);
            sim.Restart();
            Assert.AreEqual(Snap.All(fresh), Snap.All(sim), "重开后应回到初始状态");
            Assert.AreEqual(0, sim.StepCount);
            Assert.AreEqual(0, sim.Hits.Count);
            for (int i = 0; i < script.Count; i++)
            {
                sim.Step(script[i]);
                Assert.AreEqual(trace[i], Snap.All(sim) + Snap.Hits(sim).Length, "重开后第 " + (i + 1) + " 步与第一次不同");
            }
            Assert.AreEqual(hits, Snap.Hits(sim));
        }

        [Test]
        public void Restart_MidFight_SameInputSameResult()
        {
            foreach (int n in new[] { 37, 500, 1777 })
                AssertRestartEquals(Scripts.Record(0, 1, s => false, n));
        }

        [Test]
        public void Restart_AfterDefeat_SameInputSameResult()
        {
            var sim = new Simulation(Scenario.Campaign());
            var script = new List<Buttons>();
            for (int i = 0; i < 30000 && sim.Phase == Phase.Playing; i++)
            {
                sim.Step(Buttons.None);
                script.Add(Buttons.None);
            }
            AssertRestartEquals(script);
        }

        [Test]
        public void Restart_AfterVictory_SameInputSameResult()
        {
            AssertRestartEquals(Scripts.Victory());
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Dodge)]
        public void Restart_ResetsKeyEdgeState(Buttons b)
        {
            var fresh = new Simulation(Scenario.Campaign());
            fresh.Step(b);
            var sim = new Simulation(Scenario.Campaign());
            sim.Step(b);
            sim.Restart();
            sim.Step(b);
            Assert.AreEqual(Snap.All(fresh), Snap.All(sim));
        }

        [Test]
        public void Restart_CustomScenario_RestoresEnemies()
        {
            var r = Run.Duel(Run.Dummy(600, 0, 6));
            var initial = Snap.All(r.Sim);
            r.Press(1, Buttons.Punch).Until(10);
            Assert.AreEqual(Phase.Victory, r.Sim.Phase);
            r.Sim.Restart();
            Assert.AreEqual(initial, Snap.All(r.Sim));
            Assert.AreEqual(Phase.Playing, r.Sim.Phase);
        }
    }
}
