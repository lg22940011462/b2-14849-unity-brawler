using System;
using System.Collections.Generic;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>固定步长与确定性（R1.1、R1.3）。</summary>
    public class DeterminismTests
    {
        private static Simulation Endless()
        {
            return new Simulation(Scenario.Custom(1000, 1500, 1, 100, new EnemySpawn(FighterKind.Thug, 19000, 100, true)));
        }

        private static List<Buttons> LongScript()
        {
            var s = Scripts.Record(0, 2, x => false, 6000);
            if (s.Count % 2 == 1) s.RemoveAt(s.Count - 1);
            return s;
        }

        private static List<string> Trace(List<Buttons> script)
        {
            var sim = new Simulation(Scenario.Campaign());
            var t = new List<string>(script.Count);
            foreach (var b in script)
            {
                sim.Step(b);
                t.Add(Snap.All(sim) + "#" + Snap.Hits(sim));
            }
            return t;
        }

        [Test]
        public void SameScenarioSameInput_SameResult()
        {
            var script = LongScript();
            CollectionAssert.AreEqual(Trace(script), Trace(script));
        }

        /// <summary>按键是步号的函数，每帧交给 FrameDriver 的是下一步应有的按键。</summary>
        private static void DriveAndCompare(List<Buttons> script, List<string> trace, Func<int, double> frameDt, int maxFrames)
        {
            var sim = new Simulation(Scenario.Campaign());
            var driver = new FrameDriver(sim);
            for (int f = 0; f < maxFrames && sim.StepCount < script.Count; f++)
            {
                driver.Advance(frameDt(f), script[sim.StepCount]);
                if (sim.StepCount > 0)
                    Assert.AreEqual(trace[sim.StepCount - 1], Snap.All(sim) + "#" + Snap.Hits(sim), "第 " + sim.StepCount + " 步结果不同（画面帧 " + f + "）");
            }
            Assert.AreEqual(script.Count, sim.StepCount, "步数不足");
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void FrameRate_SameResultStepByStep(int fps)
        {
            var script = LongScript();
            var trace = Trace(script);
            int frames = (int)Math.Ceiling(script.Count / 60.0 * fps) + 2;
            DriveAndCompare(script, trace, f => 1.0 / fps, frames);
        }

        [Test]
        public void FrameRate_UnevenShortFrames_SameResultStepByStep()
        {
            var script = LongScript();
            var rng = new Random(11);
            DriveAndCompare(script, Trace(script), f => 0.001 + rng.NextDouble() * 0.0155, script.Count * 4);
        }

        [Test]
        public void FrameRate_UnevenLongFrames_MatchesStepping()
        {
            var script = LongScript();
            var sim = new Simulation(Scenario.Campaign());
            var driver = new FrameDriver(sim);
            var rng = new Random(23);
            var delivered = new List<Buttons>();
            double total = 0;
            while (total * 60 < script.Count - 8)
            {
                double dt = 0.001 + rng.NextDouble() * 0.099;
                total += dt;
                var held = script[Math.Min(sim.StepCount, script.Count - 1)];
                int before = sim.StepCount;
                driver.Advance(dt, held);
                for (int i = before; i < sim.StepCount; i++) delivered.Add(held);
                if (sim.Phase != Phase.Playing) break;
            }
            var reference = new Simulation(Scenario.Campaign());
            foreach (var b in delivered) reference.Step(b);
            Assert.AreEqual(Snap.All(reference) + Snap.Hits(reference), Snap.All(sim) + Snap.Hits(sim));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void FrameDriver_NoLostOrExtraSteps_TenMinutes(int fps)
        {
            var sim = Endless();
            var driver = new FrameDriver(sim);
            for (int i = 1; i <= 600 * fps; i++)
            {
                driver.Advance(1.0 / fps, Buttons.None);
                double x = i * 60.0 / fps;
                int lo = (int)Math.Floor(x - 1e-6), hi = (int)Math.Floor(x + 1e-6);
                if (sim.StepCount < lo || sim.StepCount > hi)
                    Assert.Fail(fps + " 帧第 " + i + " 帧后应有 " + hi + " 步，实际 " + sim.StepCount);
            }
            Assert.AreEqual(36000, sim.StepCount);
        }

        [Test]
        public void FrameDriver_UnevenFrameTimes_StepCountTracksElapsedTime()
        {
            var sim = Endless();
            var driver = new FrameDriver(sim);
            var rng = new Random(5);
            double total = 0;
            for (int i = 0; total < 600; i++)
            {
                double dt = 0.0005 + rng.NextDouble() * (i % 97 == 0 ? 0.25 : 0.04);
                total += dt;
                driver.Advance(dt, Buttons.None);
                int lo = (int)Math.Floor(total * 60 - 1e-6), hi = (int)Math.Floor(total * 60 + 1e-6);
                if (sim.StepCount < lo || sim.StepCount > hi)
                    Assert.Fail("累计 " + total + " 秒应有 " + hi + " 步，实际 " + sim.StepCount);
            }
        }

        [Test]
        public void FrameDriver_AccumulatesPartialFrames()
        {
            var sim = Endless();
            var driver = new FrameDriver(sim);
            driver.Advance(0, Buttons.None);
            Assert.AreEqual(0, sim.StepCount);
            driver.Advance(0.01, Buttons.None);
            Assert.AreEqual(0, sim.StepCount, "不足 1/60 秒不应推进");
            driver.Advance(0.01, Buttons.None);
            Assert.AreEqual(1, sim.StepCount);
            driver.Advance(1.0, Buttons.None);
            Assert.AreEqual(61, sim.StepCount);
        }
    }
}
