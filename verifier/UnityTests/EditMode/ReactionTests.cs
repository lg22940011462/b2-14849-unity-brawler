using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>受击、倒地、死亡与被动敌人（R5、R6.4）。</summary>
    public class ReactionTests
    {
        private static void ExpectHitstun(Run r, int id, int hitAt, int length)
        {
            for (int k = 1; k <= length; k++)
            {
                r.Until(hitAt + k - 1);
                var f = r.F(id);
                Assert.AreEqual(FighterState.Hitstun, f.State, "硬直第 " + k + " 步（第 " + r.N + " 步）");
                Assert.AreEqual(k, f.StateStep);
            }
            r.Step();
            Assert.AreNotEqual(FighterState.Hitstun, r.F(id).State, "硬直应恰好 " + length + " 步");
        }

        [Test]
        public void Hitstun_Jab14Steps()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Punch).Until(4);
            ExpectHitstun(r, 1, 5, 14);
        }

        [Test]
        public void Hitstun_Heavy20Steps()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Kick).Until(11);
            ExpectHitstun(r, 1, 12, 20);
        }

        [Test]
        public void Hitstun_SecondHitRestartsTimer()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Punch).Press(8, Buttons.Punch).Until(11);
            Assert.AreEqual(7, r.F(1).StateStep);
            ExpectHitstun(r, 1, 12, 14);
        }

        [TestCase(Buttons.Grab, 6, TestName = "Knockdown_Throw_Down40_Protected30")]
        [TestCase(Buttons.None, 20, TestName = "Knockdown_Jab3_Down40_Protected30")]
        public void Knockdown_Down40_Protected30(Buttons b, int hitAt)
        {
            var r = Run.Duel(Run.Dummy(600));
            if (b == Buttons.None) r.Press(1, Buttons.Punch).Press(8, Buttons.Punch).Press(15, Buttons.Punch);
            else r.Step(b);
            for (int k = 1; k <= 40; k++)
            {
                r.Until(hitAt + k - 1);
                Assert.AreEqual(FighterState.Down, r.F(1).State, "倒地第 " + k + " 步");
                Assert.AreEqual(k, r.F(1).StateStep);
                Assert.IsTrue(r.F(1).Invulnerable);
            }
            for (int k = 1; k <= 30; k++)
            {
                r.Step();
                Assert.AreNotEqual(FighterState.Down, r.F(1).State, "倒地应恰好 40 步");
                Assert.IsTrue(r.F(1).Invulnerable, "起身保护第 " + k + " 步");
            }
            r.Step();
            Assert.IsFalse(r.F(1).Invulnerable, "起身保护应恰好 30 步");
        }

        [TestCase(7)]
        [TestCase(30)]
        [TestCase(63)]
        public void Knockdown_DownAndProtectedCannotBeHit(int pressAt)
        {
            // 抓投第 6 步命中：倒地 6..45，保护 46..75。
            var r = Run.Duel(Run.Dummy(500));
            r.Press(1, Buttons.Grab);
            r.Press(System.Math.Max(pressAt, 24), Buttons.Punch).Until(100);
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
        }

        [Test]
        public void Knockdown_HittableAgainAfterProtection()
        {
            var r = Run.Duel(Run.Dummy(500));
            r.Press(1, Buttons.Grab).Press(72, Buttons.Punch).Until(100);
            Assert.AreEqual(2, r.Hits.Count, r.HitText());
            Assert.AreEqual(76, r.Hits[1].At);
        }

        [Test]
        public void Heavy_DoesNotKnockDown()
        {
            var r = Run.Duel(Run.Dummy(600));
            r.Press(1, Buttons.Kick).Until(12);
            Assert.AreEqual(FighterState.Hitstun, r.F(1).State);
        }

        [Test]
        public void Death_AtZeroHp_StaysInListAndCannotBeHit()
        {
            var r = Run.Duel(Run.Dummy(600, 0, 6), Run.Anchor());
            r.Press(1, Buttons.Punch).Until(5);
            var f = r.F(1);
            Assert.AreEqual(FighterState.Dead, f.State);
            Assert.LessOrEqual(f.Hp, 0);
            Assert.IsTrue(f.Invulnerable);
            r.Press(20, Buttons.Punch).Press(45, Buttons.Kick).Until(100);
            Assert.AreEqual(1, r.Hits.Count, "死亡后不能再被打中：" + r.HitText());
            Assert.AreEqual(FighterState.Dead, r.F(1).State);
            Assert.AreEqual(Phase.Playing, r.Sim.Phase);
        }

        [Test]
        public void Passive_NeverMovesOrAttacks_ButTakesDamageAndDies()
        {
            var sim = new Simulation(Scenario.Custom(5000, 1500, 1, 100,
                new EnemySpawn(FighterKind.Thug, 5600, 1500, true),
                new EnemySpawn(FighterKind.Bruiser, 9000, 200, true),
                new EnemySpawn(FighterKind.Boss, 15000, 2800, true, 30)));
            var start = sim.Fighters.Select(f => new { f.X, f.Z }).ToArray();
            var r = new Run(sim);
            for (int i = 0; i < 1500; i++)
            {
                r.Step();
                for (int id = 1; id <= 3; id++)
                {
                    var f = r.F(id);
                    Assert.AreEqual(start[id].X, f.X);
                    Assert.AreEqual(start[id].Z, f.Z);
                    Assert.IsFalse(Rules.IsAttacking(f.State), "被动敌人不应出手");
                    Assert.AreNotEqual(FighterState.Walk, f.State);
                }
            }
            Assert.AreEqual(100, r.P.Hp);
            // 依次抓投（每次 14 伤害，倒地后等起身保护结束）直到打死。
            for (int i = 0; i < 3; i++)
            {
                r.Step(Buttons.Grab);
                for (int w = 0; w < 100; w++) r.Step();
            }
            Assert.AreEqual(FighterState.Dead, r.F(1).State, r.HitText());
            Assert.AreEqual(3, r.HitsOn(1), r.HitText());
        }

        [Test]
        public void Victory_Custom_WhenAllDead_ThenFrozen()
        {
            var r = Run.Duel(Run.Dummy(600, 0, 6), Run.Dummy(900, 0, 6));
            r.Press(1, Buttons.Punch).Until(4);
            Assert.AreEqual(Phase.Playing, r.Sim.Phase);
            r.Step();
            Assert.AreEqual(Phase.Victory, r.Sim.Phase, "清空即胜利");
            Assert.AreEqual(1, r.Sim.District);
            FlowTests.AssertFrozen(r.Sim);
        }
    }
}
