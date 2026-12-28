using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>命中判定（R3）。</summary>
    public class HitTests
    {
        private static Run Single(Buttons b, int facing, int dx, int dz)
        {
            var r = Run.Custom(Rules.PlayerX, Rules.Z0, facing, 100, Run.Dummy(dx, dz));
            r.Step(b).Until(50);
            return r;
        }

        [TestCase(Buttons.Punch, 1200)]
        [TestCase(Buttons.Kick, 1500)]
        [TestCase(Buttons.Grab, 800)]
        public void Reach_InclusiveEdge_BothFacings(Buttons b, int reach)
        {
            foreach (int facing in new[] { 1, -1 })
            {
                var at = Single(b, facing, facing * reach, 0);
                Assert.AreEqual(1, at.Hits.Count, "X 差 " + reach + " 应命中，朝向 " + facing);
                var beyond = Single(b, facing, facing * (reach + 1), 0);
                Assert.AreEqual(0, beyond.Hits.Count, "X 差 " + (reach + 1) + " 应打空，朝向 " + facing);
            }
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        [TestCase(Buttons.Grab)]
        public void Reach_BehindMisses_SameXHits(Buttons b)
        {
            foreach (int facing in new[] { 1, -1 })
            {
                Assert.AreEqual(0, Single(b, facing, -facing, 0).Hits.Count, "背后 1 单位应打空，朝向 " + facing);
                Assert.AreEqual(1, Single(b, facing, 0, 0).Hits.Count, "X 相同视为朝向一侧，朝向 " + facing);
            }
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        [TestCase(Buttons.Grab)]
        public void Depth_400Hits_401Misses(Buttons b)
        {
            foreach (int sign in new[] { 1, -1 })
            {
                Assert.AreEqual(1, Single(b, 1, 500, sign * 400).Hits.Count, "Z 差 400 应命中");
                Assert.AreEqual(0, Single(b, 1, 500, sign * 401).Hits.Count, "Z 差 401 应打空");
            }
        }

        [Test]
        public void Reach_Jab2Is1200_Jab3Is1300()
        {
            // 近处靶子 1 负责接招；2 号在 1201、3 号在 1300、4 号在 1301。
            var r = Run.Duel(Run.Dummy(500), Run.Dummy(1201), Run.Dummy(1300, 100), Run.Dummy(1301, -100));
            r.Press(1, Buttons.Punch).Press(8, Buttons.Punch).Press(15, Buttons.Punch).Until(60);
            Assert.AreEqual(3, r.HitsOn(1), r.HitText());
            CollectionAssert.AreEqual(new[] { Move.Jab3 }, r.Hits.Where(h => h.E.TargetId == 2).Select(h => h.E.Move).ToArray(), r.HitText());
            CollectionAssert.AreEqual(new[] { Move.Jab3 }, r.Hits.Where(h => h.E.TargetId == 3).Select(h => h.E.Move).ToArray(), r.HitText());
            Assert.AreEqual(0, r.HitsOn(4), r.HitText());
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        public void OneHitPerSwingPerTarget(Buttons b)
        {
            var r = Single(b, 1, 500, 0);
            Assert.AreEqual(1, r.Hits.Count, "一次出招对同一目标只结算一次：" + r.HitText());
        }

        [Test]
        public void OneHitPerSwing_NewSwingHitsAgain()
        {
            var r = Run.Duel(Run.Dummy(500));
            r.Press(1, Buttons.Punch).Press(20, Buttons.Punch).Until(50);
            Assert.AreEqual(2, r.Hits.Count, r.HitText());
        }

        [TestCase(Buttons.Punch, 6)]
        [TestCase(Buttons.Kick, 16)]
        public void MultiTarget_OneSwingHitsAllInRange(Buttons b, int dmg)
        {
            var r = Run.Duel(Run.Dummy(300, 300), Run.Dummy(700, -300), Run.Dummy(1100));
            r.Step(b).Until(50);
            Assert.AreEqual(3, r.Hits.Count, r.HitText());
            for (int id = 1; id <= 3; id++)
            {
                Assert.AreEqual(1, r.HitsOn(id), r.HitText());
                Assert.AreEqual(30 - dmg, r.F(id).Hp);
            }
            Assert.AreEqual(1, r.Hits.Select(h => h.At).Distinct().Count(), "同时在范围内应同一步结算");
        }

        [Test]
        public void Throw_PicksNearestOnly()
        {
            var r = Run.Duel(Run.Dummy(700), Run.Dummy(300), Run.Dummy(500));
            r.Step(Buttons.Grab).Until(40);
            Assert.AreEqual(1, r.Hits.Count, "抓投整个出招只抓一人：" + r.HitText());
            Assert.AreEqual(2, r.Hits[0].E.TargetId, r.HitText());
        }

        [TestCase(200, -200)]
        [TestCase(-200, 200)]
        public void Throw_EqualDistance_PicksLowerId(int dz1, int dz2)
        {
            var r = Run.Duel(Run.Dummy(500, dz1), Run.Dummy(500, dz2));
            r.Step(Buttons.Grab).Until(40);
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
            Assert.AreEqual(1, r.Hits[0].E.TargetId, r.HitText());
        }

        [Test]
        public void Throw_IgnoresCloserTargetBehind()
        {
            var r = Run.Duel(Run.Dummy(-100), Run.Dummy(700));
            r.Step(Buttons.Grab).Until(40);
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
            Assert.AreEqual(2, r.Hits[0].E.TargetId);
        }

        [Test]
        public void LateEntry_TargetBecomingHittableMidActive_IsHit()
        {
            // 抓投在第 6 步命中：倒地 6..45，保护 46..75。轻拳第 70 步按下，命中段 74..76。
            var r = Run.Duel(Run.Dummy(500));
            r.Press(1, Buttons.Grab).Press(70, Buttons.Punch).Until(100);
            Assert.AreEqual(2, r.Hits.Count, r.HitText());
            Assert.AreEqual(76, r.Hits[1].At, "应在保护结束后的那个命中步结算：" + r.HitText());
        }

        [Test]
        public void Throw_LateEntry_SecondActiveStep_IsHit()
        {
            // 同上的保护期 46..75。第二次抓投第 70 步按下，命中段 75..76，保护在第 2 个命中步才结束。
            var r = Run.Duel(Run.Dummy(500));
            r.Press(1, Buttons.Grab).Press(70, Buttons.Grab).Until(100);
            Assert.AreEqual(2, r.Hits.Count, r.HitText());
            Assert.AreEqual(76, r.Hits[1].At, "应在抓投的第 2 个命中步结算：" + r.HitText());
        }
    }

    /// <summary>连段（R4）。</summary>
    public class ComboTests
    {
        // Jab1 在第 1 步按下：起手 1..4，命中 5..7，收招第 k 步 = 第 7+k 步。
        private static Run AfterJab1(int dummyDx = 600)
        {
            var r = Run.Duel(Run.Dummy(dummyDx), Run.Anchor());
            r.Press(1, Buttons.Punch);
            return r;
        }

        // Jab2 在第 8 步按下：收招第 k 步 = 第 14+k 步。
        private static Run AfterJab2()
        {
            var r = AfterJab1();
            r.Press(8, Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab2, 1);
            return r;
        }

        [TestCase(1, Buttons.Punch, Move.Jab2)]
        [TestCase(2, Buttons.Punch, Move.Jab2)]
        [TestCase(6, Buttons.Punch, Move.Jab2)]
        [TestCase(1, Buttons.Kick, Move.Heavy)]
        [TestCase(6, Buttons.Kick, Move.Heavy)]
        [TestCase(3, Buttons.Kick | Buttons.Punch, Move.Heavy)]
        public void Window_FromJab1_Accepted(int k, Buttons b, Move next)
        {
            var r = AfterJab1();
            r.Press(7 + k, b);
            r.ExpectState(0, FighterState.Startup, next, 1, "收招第 " + k + " 步接招");
        }

        [TestCase(1, Buttons.Punch, Move.Jab3)]
        [TestCase(6, Buttons.Punch, Move.Jab3)]
        [TestCase(1, Buttons.Kick, Move.Heavy)]
        [TestCase(6, Buttons.Kick, Move.Heavy)]
        public void Window_FromJab2_Accepted(int k, Buttons b, Move next)
        {
            var r = AfterJab2();
            r.Press(14 + k, b);
            r.ExpectState(0, FighterState.Startup, next, 1, "收招第 " + k + " 步接招");
        }

        [TestCase(Buttons.Punch)]
        [TestCase(Buttons.Kick)]
        public void Window_Step7_Rejected(Buttons b)
        {
            var r = AfterJab1();
            r.Press(14, b);
            r.ExpectState(0, FighterState.Recovery, Move.Jab1, 7, "第 7 步按键无效");
            r.Step().Step();
            r.ExpectFree("Jab1 结束");

            var r2 = AfterJab2();
            r2.Press(21, b);
            r2.ExpectState(0, FighterState.Recovery, Move.Jab2, 7, "第 7 步按键无效");
        }

        [TestCase(2)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void Window_PressDuringStartupOrActive_Ignored(int at)
        {
            foreach (var b in new[] { Buttons.Punch, Buttons.Kick })
            {
                var r = Run.Duel(Run.Dummy(600));
                r.Press(1, Buttons.Punch);
                if (at == 2 && b == Buttons.Punch) continue; // 第 2 步轻拳键仍是按住状态
                r.Press(at, b).Until(8);
                r.ExpectState(0, FighterState.Recovery, Move.Jab1, 1, "命中段/起手的按键不应缓存");
                r.Until(16);
                r.ExpectFree("Jab1 结束");
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void Whiff_CannotChain(int k)
        {
            foreach (var b in new[] { Buttons.Punch, Buttons.Kick })
            {
                var r = AfterJab1(5000);
                r.Press(7 + k, b);
                r.ExpectState(0, FighterState.Recovery, Move.Jab1, k, "打空不能接招");
            }
        }

        [Test]
        public void Whiff_Jab2MissAfterJab1Hit_CannotChain()
        {
            // 靶子被 Jab1 打死，Jab2 打空。
            foreach (var b in new[] { Buttons.Punch, Buttons.Kick })
                foreach (int k in new[] { 1, 6 })
                {
                    var r = Run.Duel(Run.Dummy(600, 0, 6), Run.Anchor());
                    r.Press(1, Buttons.Punch).Press(8, Buttons.Punch);
                    r.ExpectState(0, FighterState.Startup, Move.Jab2, 1, "Jab1 已命中应可接招");
                    r.Press(14 + k, b);
                    r.ExpectState(0, FighterState.Recovery, Move.Jab2, k, "Jab2 打空不能接招");
                }
        }

        [Test]
        public void Whiff_AfterEarlierHit_CannotChain()
        {
            // 第一拳打死靶子；之后另起的一拳打空，此前命中过也不能接招。
            var r = Run.Duel(Run.Dummy(600, 0, 6), Run.Anchor());
            r.Press(1, Buttons.Punch).Press(20, Buttons.Punch).Press(27, Buttons.Punch);
            r.ExpectState(0, FighterState.Recovery, Move.Jab1, 1, "本次出招打空不能接招");
        }

        [TestCase(1, Buttons.Punch)]
        [TestCase(1, Buttons.Kick)]
        [TestCase(6, Buttons.Punch)]
        [TestCase(6, Buttons.Kick)]
        public void Finishers_CannotChain(int k, Buttons b)
        {
            var jab3 = AfterJab2();
            jab3.Press(15, Buttons.Punch); // Jab3：起手 15..19，命中 20..22，收招第 k 步 = 22+k
            jab3.ExpectState(0, FighterState.Startup, Move.Jab3, 1);
            jab3.Press(22 + k, b);
            jab3.ExpectState(0, FighterState.Recovery, Move.Jab3, k, "Jab3 不能接招");

            var heavy = Run.Duel(Run.Dummy(600));
            heavy.Press(1, Buttons.Kick).Press(15 + k, b); // 起手 1..11，命中 12..15
            heavy.ExpectState(0, FighterState.Recovery, Move.Heavy, k, "Heavy 不能接招");

            var thr = Run.Duel(Run.Dummy(600));
            thr.Press(1, Buttons.Grab).Press(7 + k, b); // 起手 1..5，命中 6..7
            thr.ExpectState(0, FighterState.Recovery, Move.Throw, k, "Throw 不能接招");
        }

        [TestCase(1, Buttons.Dodge)]
        [TestCase(3, Buttons.Dodge)]
        [TestCase(6, Buttons.Dodge)]
        [TestCase(1, Buttons.Grab)]
        [TestCase(3, Buttons.Grab)]
        [TestCase(6, Buttons.Grab)]
        public void Window_DodgeAndGrabInvalid(int k, Buttons b)
        {
            var r = AfterJab1();
            r.Press(7 + k, b);
            r.ExpectState(0, FighterState.Recovery, Move.Jab1, k, "窗口内闪避和抓投无效");
            var r2 = AfterJab2();
            r2.Press(14 + k, b);
            r2.ExpectState(0, FighterState.Recovery, Move.Jab2, k, "窗口内闪避和抓投无效");
        }

        [Test]
        public void Window_HeldKeyDoesNotChain()
        {
            var r = Run.Duel(Run.Dummy(600));
            for (int i = 0; i < 40; i++) r.Step(Buttons.Punch);
            Assert.AreEqual(1, r.Hits.Count, r.HitText());
        }
    }
}
