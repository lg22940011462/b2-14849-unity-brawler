using System.Collections.Generic;
using System.Linq;
using AlleyDock.Core;
using AlleyDock.Game;
using NUnit.Framework;

namespace AlleyDock.Tests
{
    public class CoreTests
    {
        private static EnemySpawn Dummy(int x, int z = 1500, int? hp = null, FighterKind kind = FighterKind.Thug) =>
            new EnemySpawn(kind, x, z, true, hp);

        private static Simulation Arena(params EnemySpawn[] enemies) =>
            new Simulation(Scenario.Custom(5000, 1500, 1, 100, enemies));

        private static void Run(Simulation s, int steps, Buttons held = Buttons.None)
        {
            for (var i = 0; i < steps; i++) s.Step(held);
        }

        private static void Until(Simulation s, System.Func<bool> done)
        {
            for (var i = 0; i < 2000 && !done(); i++) s.Step(Buttons.None);
            Assert.IsTrue(done(), "condition not reached within 2000 steps");
        }

        private static void AssertState(FighterView f, FighterState state, int step, Move move = Move.None)
        {
            Assert.AreEqual((state, step, move), (f.State, f.StateStep, f.Move));
        }

        [Test]
        public void JabTimingIsFourThreeEightAndActsAgainOnStepSixteen()
        {
            var s = Arena(Dummy(15000));
            s.Step(Buttons.Punch);
            AssertState(s.Fighters[0], FighterState.Startup, 1, Move.Jab1);
            Run(s, 3);
            AssertState(s.Fighters[0], FighterState.Startup, 4, Move.Jab1);
            s.Step(Buttons.None);
            AssertState(s.Fighters[0], FighterState.Active, 1, Move.Jab1);
            Run(s, 3);
            AssertState(s.Fighters[0], FighterState.Recovery, 1, Move.Jab1);
            Run(s, 7);
            AssertState(s.Fighters[0], FighterState.Recovery, 8, Move.Jab1);
            s.Step(Buttons.Kick);
            AssertState(s.Fighters[0], FighterState.Startup, 1, Move.Heavy);
        }

        [Test]
        public void HeldActionKeyFiresOnceAndPriorityIsDodgeGrabKickPunch()
        {
            var s = Arena(Dummy(15000));
            Run(s, 40, Buttons.Punch);
            Assert.AreEqual(FighterState.Idle, s.Fighters[0].State);

            var all = Buttons.Punch | Buttons.Kick | Buttons.Grab | Buttons.Dodge;
            s.Restart();
            s.Step(all);
            Assert.AreEqual(FighterState.Dodge, s.Fighters[0].State);
            s.Restart();
            s.Step(all & ~Buttons.Dodge);
            Assert.AreEqual(Move.Throw, s.Fighters[0].Move);
            s.Restart();
            s.Step(Buttons.Kick | Buttons.Punch);
            Assert.AreEqual(Move.Heavy, s.Fighters[0].Move);
        }

        [Test]
        public void OppositeDirectionsCancel()
        {
            var s = Arena(Dummy(15000));
            s.Step(Buttons.Left | Buttons.Right | Buttons.Up);
            Assert.AreEqual((5000, 1540, 1), (s.Fighters[0].X, s.Fighters[0].Z, s.Fighters[0].Facing));
            s.Step(Buttons.Left);
            Assert.AreEqual((4940, -1), (s.Fighters[0].X, s.Fighters[0].Facing));
        }

        [TestCase(6200, 1500, true)]
        [TestCase(6201, 1500, false)]
        [TestCase(5000, 1900, true)]
        [TestCase(5000, 1901, false)]
        [TestCase(4999, 1500, false)]
        public void JabRangeAndDepthAreInclusive(int x, int z, bool hit)
        {
            var s = Arena(Dummy(x, z));
            s.Step(Buttons.Punch);
            Run(s, 30);
            Assert.AreEqual(hit ? 1 : 0, s.Hits.Count);
        }

        [Test]
        public void OneSwingHitsEachTargetOnce()
        {
            var s = Arena(Dummy(5800), Dummy(6000));
            s.Step(Buttons.Kick);
            Run(s, 40);
            CollectionAssert.AreEqual(new[] { 1, 2 }, s.Hits.Select(h => h.TargetId));
            Assert.AreEqual(14, s.Fighters[1].Hp);
        }

        [Test]
        public void ThrowTakesNearestThenLowestId()
        {
            var s = Arena(Dummy(5700), Dummy(5500), Dummy(5500));
            s.Step(Buttons.Grab);
            Run(s, 30);
            Assert.AreEqual(2, s.Hits.Single().TargetId);
        }

        [TestCase(1, true)]
        [TestCase(6, true)]
        [TestCase(7, false)]
        public void ComboWindowIsRecoveryStepsOneToSix(int recoveryStep, bool chains)
        {
            var s = Arena(Dummy(6000, 1500, 100));
            s.Step(Buttons.Punch);
            Run(s, 6 + recoveryStep - 1);
            s.Step(Buttons.Punch);
            Assert.AreEqual(chains ? Move.Jab2 : Move.Jab1, s.Fighters[0].Move);
        }

        [Test]
        public void ComboNeedsAHit()
        {
            var s = Arena(Dummy(15000));
            s.Step(Buttons.Punch);
            Run(s, 6);
            s.Step(Buttons.Punch);
            Assert.AreEqual(Move.Jab1, s.Fighters[0].Move);
        }

        [Test]
        public void ThirdJabKnocksDownThenProtects()
        {
            var s = Arena(Dummy(6000, 1500, 100));
            s.Step(Buttons.Punch);
            foreach (var _ in new[] { 2, 3 })
            {
                Until(s, () => s.Fighters[0].State == FighterState.Recovery);
                s.Step(Buttons.Punch);
            }
            Until(s, () => s.Fighters[1].State == FighterState.Down);
            CollectionAssert.AreEqual(new[] { Move.Jab1, Move.Jab2, Move.Jab3 }, s.Hits.Select(h => h.Move));
            Run(s, 39);
            AssertState(s.Fighters[1], FighterState.Down, 40);
            for (var i = 0; i < 30; i++)
            {
                s.Step(Buttons.None);
                Assert.IsTrue(s.Fighters[1].Invulnerable);
                Assert.AreNotEqual(FighterState.Down, s.Fighters[1].State);
            }
            s.Step(Buttons.None);
            Assert.IsFalse(s.Fighters[1].Invulnerable);
        }

        [Test]
        public void DodgeIsSafeFromStepThreeToTwelveAndGoesBackwards()
        {
            var s = Arena(Dummy(15000));
            s.Step(Buttons.Dodge);
            for (var step = 1; step <= 24; step++)
            {
                var me = s.Fighters[0];
                Assert.AreEqual(step >= 3 && step <= 12, me.Invulnerable, "step " + step);
                Assert.AreEqual(5000 - 90 * step, me.X);
                s.Step(Buttons.None);
            }
            Assert.AreEqual(FighterState.Idle, s.Fighters[0].State);
        }

        [Test]
        public void SimultaneousHitsTrade()
        {
            // 混混 18 步起手；玩家重踢 11 步起手，晚 7 步出手两边同一步命中。
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100, new EnemySpawn(FighterKind.Thug, 6000, 1500)));
            Until(s, () => s.Fighters[1].State == FighterState.Startup);
            Run(s, 6);
            s.Step(Buttons.Kick);
            Run(s, 11);
            Assert.AreEqual(2, s.Hits.Count);
            Assert.AreEqual(s.Hits[0].Step, s.Hits[1].Step);
        }

        [Test]
        public void FrameRateDoesNotChangeResults()
        {
            var expected = Replay(60);
            CollectionAssert.AreEqual(expected, Replay(30));
            CollectionAssert.AreEqual(expected, Replay(144));
        }

        private static List<string> Replay(int fps)
        {
            var s = new Simulation(Scenario.Campaign());
            var driver = new FrameDriver(s);
            // 按键每 0.5 秒换一次：30、60、144 帧在这个边界上都是整数帧，看到的键序列一致。
            var script = new[] { Buttons.Right, Buttons.Punch, Buttons.None, Buttons.Punch, Buttons.Up, Buttons.Kick, Buttons.Dodge, Buttons.Grab };
            var log = new List<string>();
            for (var half = 0; half < 120; half++)
            {
                var held = script[half * 7 % 11 % script.Length];
                for (var frame = 0; frame < fps / 2; frame++) driver.Advance(1.0 / fps, held);
                log.Add(s.StepCount + ":" + string.Join(";", s.Fighters.Select(f => $"{f.X},{f.Z},{f.Hp},{f.State},{f.StateStep}")) + s.Hits.Count);
            }
            return log;
        }

        [Test]
        public void FrameDriverNeitherDropsNorAddsSteps()
        {
            foreach (var fps in new[] { 24, 30, 60, 75, 144, 240, 1000 })
            {
                var s = Arena(Dummy(15000));
                var driver = new FrameDriver(s);
                for (var i = 0; i < fps * 600; i++) driver.Advance(1.0 / fps, Buttons.None);
                Assert.AreEqual(36000, s.StepCount, "fps " + fps);
            }
        }

        [Test]
        public void AtMostTwoAttackersAndNobodyFreezes()
        {
            var spawns = Enumerable.Range(0, 6)
                .Select(i => new EnemySpawn(i % 2 == 0 ? FighterKind.Thug : FighterKind.Bruiser, 7000 + i * 400, i * 500, false, 500))
                .Append(new EnemySpawn(FighterKind.Boss, 12000, 1500, false, 69))
                .ToArray();
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100000, spawns));
            var still = new int[8];
            var last = new (int, int)[8];
            for (var step = 0; step < 6000; step++)
            {
                s.Step(Buttons.None);
                Assert.LessOrEqual(s.Fighters.Skip(1).Count(f => f.State == FighterState.Startup || f.State == FighterState.Active), 2);
                for (var i = 1; i < 8; i++)
                {
                    var f = s.Fighters[i];
                    still[i] = last[i] == (f.X, f.Z) ? still[i] + 1 : 0;
                    last[i] = (f.X, f.Z);
                    Assert.LessOrEqual(still[i], 180, $"enemy {i} at step {step}");
                }
            }
            Assert.Greater(s.Hits.Count, 20);
        }

        [TestCase(70, false)]
        [TestCase(69, true)]
        public void BossChargesOnlyBelowHalf(int hp, bool charges)
        {
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100000,
                new EnemySpawn(FighterKind.Boss, 12000, 300, false, hp),
                new EnemySpawn(FighterKind.Thug, 7000, 1500),
                new EnemySpawn(FighterKind.Thug, 8000, 1500)));
            var used = false;
            for (var step = 0; step < (charges ? 600 : 3000); step++)
            {
                s.Step(Buttons.None);
                used |= s.Fighters[1].Move == Move.Charge;
            }
            Assert.AreEqual(charges, used);
        }

        [Test]
        public void ChargeMovesAndKnocksDown()
        {
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100, new EnemySpawn(FighterKind.Boss, 8000, 1500, false, 60)));
            Until(s, () => s.Fighters[1].Move == Move.Charge);
            var x = s.Fighters[1].X;
            Run(s, 23);
            AssertState(s.Fighters[1], FighterState.Startup, 24, Move.Charge);
            s.Step(Buttons.None);
            Assert.AreEqual(x - 180, s.Fighters[1].X);
            Run(s, 19);
            Assert.AreEqual(x - 3600, s.Fighters[1].X);
            Assert.AreEqual((Move.Charge, 18), (s.Hits.Single().Move, s.Hits.Single().Damage));
            Assert.AreEqual(FighterState.Down, s.Fighters[0].State);
        }

        [Test]
        public void PassiveEnemiesStayPutAndCanDie()
        {
            var s = Arena(Dummy(6000, 1500, 6));
            Run(s, 600);
            Assert.AreEqual((6000, FighterState.Idle), (s.Fighters[1].X, s.Fighters[1].State));
            s.Step(Buttons.Punch);
            Run(s, 10);
            Assert.AreEqual(FighterState.Dead, s.Fighters[1].State);
            Assert.AreEqual(Phase.Victory, s.Phase);
            var steps = s.StepCount;
            s.Step(Buttons.Right);
            Assert.AreEqual(steps, s.StepCount);
        }

        [Test]
        public void AutoPlayerClearsCampaignAndRestartReplaysIdentically()
        {
            var s = new Simulation(Scenario.Campaign());
            var keys = new List<Buttons>();
            var bot = new AutoPlayer();
            var entries = 0;
            var district = 1;
            while (s.Phase == Phase.Playing && s.StepCount < 20000)
            {
                var key = bot.Next(s);
                keys.Add(key);
                s.Step(key);
                if (s.District == district) continue;
                district = s.District;
                entries++;
                Assert.AreEqual((1000, 1500, 0), (s.Fighters[0].X, s.Fighters[0].Z, s.Fighters[0].Id));
            }
            Assert.AreEqual((Phase.Victory, 3, 2), (s.Phase, s.District, entries));
            var first = (s.StepCount, s.Fighters[0].Hp, string.Join(";", s.Hits.Select(h => $"{h.Step},{h.AttackerId},{h.TargetId},{h.Move}")));

            s.Restart();
            Assert.AreEqual((0, 1, Phase.Playing, 0, 4), (s.StepCount, s.District, s.Phase, s.Hits.Count, s.Fighters.Count));
            foreach (var key in keys) s.Step(key);
            Assert.AreEqual(first, (s.StepCount, s.Fighters[0].Hp, string.Join(";", s.Hits.Select(h => $"{h.Step},{h.AttackerId},{h.TargetId},{h.Move}"))));
        }

        private static int StunLength(Simulation s, int fighter)
        {
            var steps = 0;
            for (; s.Fighters[fighter].State == FighterState.Hitstun && steps < 100; steps++) s.Step(Buttons.None);
            return steps;
        }

        [TestCase(Buttons.Punch, 14)]
        [TestCase(Buttons.Kick, 20)]
        public void PlayerHitsStunForTheTabledSteps(Buttons key, int stun)
        {
            var s = Arena(Dummy(6000, 1500, 100));
            s.Step(key);
            Until(s, () => s.Hits.Count > 0);
            Assert.AreEqual(stun, StunLength(s, 1));
        }

        [Test]
        public void EnemySwingStunsSixteenStepsAndNeverHitsOtherEnemies()
        {
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100,
                new EnemySpawn(FighterKind.Thug, 6000, 1500), Dummy(5000, 1500, 100)));
            Until(s, () => s.Hits.Count > 0);
            Assert.AreEqual(16, StunLength(s, 0));
            for (var i = 0; i < 600; i++) s.Step(Buttons.None);
            Assert.IsTrue(s.Hits.All(h => h.TargetId == 0));
        }

        [Test]
        public void KeysPressedWhileBusyAreNotBuffered()
        {
            var s = Arena(Dummy(15000));
            s.Step(Buttons.Kick);
            s.Step(Buttons.None);
            Run(s, 60, Buttons.Punch);
            Assert.AreEqual(FighterState.Idle, s.Fighters[0].State);
        }

        [Test]
        public void NextDistrictHealsTwentyWithoutExceedingFullHealth()
        {
            var s = new Simulation(Scenario.Campaign());
            var bot = new AutoPlayer();
            var before = 0;
            var heals = new List<(int, int)>();
            for (var i = 0; i < 20000 && s.Phase == Phase.Playing; i++)
            {
                var district = s.District;
                before = s.Fighters[0].Hp;
                s.Step(bot.Next(s));
                if (s.District != district) heals.Add((before, s.Fighters[0].Hp));
            }
            Assert.AreEqual(2, heals.Count);
            foreach (var (was, now) in heals) Assert.AreEqual(System.Math.Min(100, was + 20), now);
        }

        [Test]
        public void TargetEnteringRangeOnALaterActiveStepIsHit()
        {
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100, new EnemySpawn(FighterKind.Thug, 9000, 1500)));
            Until(s, () => s.Fighters[1].X - 5000 <= 1445);
            Assert.Greater(s.Fighters[1].X - 5000, 1375);
            var pressed = s.StepCount + 1;
            s.Step(Buttons.Punch);
            Run(s, 6);
            Assert.Greater(s.Hits.Single().Step, pressed + 4, "首个命中步时还在范围外");
        }

        [TestCase(Buttons.Kick, Move.Heavy)]
        [TestCase(Buttons.Punch | Buttons.Dodge, Move.Jab2)]
        [TestCase(Buttons.Dodge, Move.Jab1)]
        [TestCase(Buttons.Grab, Move.Jab1)]
        public void ComboWindowAcceptsOnlyPunchAndKick(Buttons key, Move expected)
        {
            var s = Arena(Dummy(6000, 1500, 100));
            s.Step(Buttons.Punch);
            Until(s, () => s.Fighters[0].State == FighterState.Recovery);
            s.Step(key);
            Assert.AreEqual(expected, s.Fighters[0].Move);
        }

        [TestCase(Buttons.Kick, Move.Heavy)]
        [TestCase(Buttons.Grab, Move.Throw)]
        public void HeavyAndThrowCannotBeChained(Buttons key, Move move)
        {
            var s = Arena(Dummy(5700, 1500, 100));
            s.Step(key);
            Until(s, () => s.Fighters[0].State == FighterState.Recovery);
            s.Step(Buttons.Punch);
            Assert.AreEqual((FighterState.Recovery, move), (s.Fighters[0].State, s.Fighters[0].Move));
        }

        [Test]
        public void BeingHitInterruptsAndRestartsStun()
        {
            var s = new Simulation(Scenario.Custom(5000, 1500, 1, 100, new EnemySpawn(FighterKind.Thug, 6000, 1500, false, 100)));
            Until(s, () => s.Fighters[1].State == FighterState.Startup);
            s.Step(Buttons.Punch);
            Until(s, () => s.Hits.Count == 1);
            AssertState(s.Fighters[1], FighterState.Hitstun, 1);
            Until(s, () => s.Fighters[0].State == FighterState.Recovery);
            s.Step(Buttons.Punch);
            Until(s, () => s.Hits.Count == 2);
            AssertState(s.Fighters[1], FighterState.Hitstun, 1);
            Assert.AreEqual(14, StunLength(s, 1));
        }

        [TestCase(Buttons.Right, 1)]
        [TestCase(Buttons.Left, -1)]
        public void DodgeFollowsTheHeldDirection(Buttons direction, int sign)
        {
            var s = Arena(Dummy(15000));
            s.Step(direction | Buttons.Dodge);
            Run(s, 23);
            Assert.AreEqual(5000 + sign * 90 * 24, s.Fighters[0].X);
        }

        [Test]
        public void EmptyHandedPlayerIsDefeated()
        {
            var s = new Simulation(Scenario.Campaign());
            while (s.Phase == Phase.Playing && s.StepCount < 20000) s.Step(Buttons.None);
            Assert.AreEqual(Phase.Defeat, s.Phase);
            Assert.AreEqual(0, s.Fighters[0].Hp);
        }
    }
}
