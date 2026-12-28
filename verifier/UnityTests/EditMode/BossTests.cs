using System;
using System.Collections.Generic;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>头目冲撞（R6.3）。冲撞何时发动是自由的，只检查约束。</summary>
    public class BossTests
    {
        private const int HighHp = 100000;

        private static Run BossDuel(int bossHp, params EnemySpawn[] others)
        {
            var boss = new EnemySpawn(FighterKind.Boss, 5600, Rules.Z0, false, bossHp);
            return Run.Custom(Rules.PlayerX, Rules.Z0, 1, HighHp, new[] { boss }.Concat(others).ToArray());
        }

        /// <summary>第 1 步出轻拳，第 5 步打掉 6 点。返回生命首次变化的步号。</summary>
        private static Run Jabbed(int bossHp, params EnemySpawn[] others)
        {
            var r = BossDuel(bossHp, others);
            r.Press(1, Buttons.Punch).Until(5);
            Assert.AreEqual(bossHp - 6, r.F(1).Hp, r.HitText());
            return r;
        }

        private static int? FirstCharge(Run r, int steps, Func<int, Buttons> input)
        {
            for (int i = 0; i < steps; i++)
            {
                r.Step(input(i));
                var b = r.F(1);
                if (b.Move == Move.Charge) return r.N;
                if (r.Sim.Phase != Phase.Playing) return null;
            }
            return null;
        }

        private static Buttons Idle(int i) { return Buttons.None; }

        /// <summary>绕圈走：右、上、左、下。</summary>
        private static Buttons Circle(int i)
        {
            switch (i / 40 % 4)
            {
                case 0: return Buttons.Right;
                case 1: return Buttons.Up;
                case 2: return Buttons.Left;
                default: return Buttons.Down;
            }
        }

        [Test]
        public void Charge_NeverAtFullHp()
        {
            var r = BossDuel(140);
            Assert.IsNull(FirstCharge(r, 3000, Idle), "生命不低于一半时不得冲撞");
            Assert.IsNull(FirstCharge(r, 3000, Circle), "生命不低于一半时不得冲撞");
        }

        [Test]
        public void Charge_NotAtExactlyHalf70()
        {
            var r = Jabbed(76);
            Assert.AreEqual(70, r.F(1).Hp);
            Assert.IsNull(FirstCharge(r, 2000, Idle), "生命 70 不算低于一半");
        }

        [TestCase("idle")]
        [TestCase("circle")]
        [TestCase("retreat")]
        public void Charge_UsedWithin600StepsAfterDroppingBelowHalf(string style)
        {
            var r = Jabbed(75);
            Assert.AreEqual(69, r.F(1).Hp);
            Func<int, Buttons> input = Idle;
            if (style == "circle") input = Circle;
            if (style == "retreat") input = i => i >= 20 && i < 90 ? Buttons.Left : Buttons.None;
            int? at = FirstCharge(r, 600, input);
            Assert.IsNotNull(at, "生命降到 69 后 600 步内没有冲撞");
        }

        [Test]
        public void Charge_UsedWhileOtherEnemiesAlive()
        {
            var r = Jabbed(75, Run.Anchor());
            Assert.IsNotNull(FirstCharge(r, 600, Idle), "场上还有其他敌人时，生命降到 69 后 600 步内也应冲撞");
        }

        /// <summary>空按到头目下一次冲撞起手第 1 步；steps 步内没有则返回 false。</summary>
        private static bool RunToCharge(Run r, int steps)
        {
            for (int i = 0; i < steps && r.Sim.Phase == Phase.Playing; i++)
            {
                r.Step();
                var b = r.F(1);
                if (b.Move == Move.Charge && b.State == FighterState.Startup && b.StateStep == 1) return true;
            }
            return false;
        }

        [Test]
        public void Charge_InterruptedStartup_DoesNotRestartCooldown()
        {
            // 对照局：一直站着，量出一次完整冲撞结束后隔多少步才有下一次。冷却多长由实现决定。
            var control = Jabbed(75);
            Assert.IsTrue(RunToCharge(control, 600), "生命降到 69 后 600 步内没有冲撞");
            bool started = false;
            do
            {
                control.Step();
                var b = control.F(1);
                started = b.Move == Move.Charge && b.State == FighterState.Startup && b.StateStep == 1;
            }
            while (!started && control.F(1).Move == Move.Charge);
            int ended = control.N;
            if (!started && !RunToCharge(control, 3000)) Assert.Inconclusive("对照局里没有第二次冲撞，无法比较");
            int full = control.N - ended;

            // 同样的开局，走近并用轻拳打断第一次冲撞的起手。
            var r = Jabbed(75);
            RunToCharge(r, 600);
            bool punched = false;
            while (r.F(1).Move == Move.Charge && r.F(1).State == FighterState.Startup)
            {
                int dx = r.F(1).X - r.P.X;
                var toward = dx >= 0 ? Buttons.Right : Buttons.Left;
                if (punched) r.Step();
                else if (Math.Abs(dx) <= 1200 && (dx == 0 || Math.Sign(dx) == r.P.Facing))
                {
                    r.Step(Buttons.Punch);
                    punched = true;
                }
                else r.Step(toward);
            }
            if (r.F(1).State != FighterState.Hitstun) Assert.Inconclusive("没能在起手期间打断冲撞");

            // 从打断那一步起算，必须短于完整用过后的间隔；下限 60 步留给硬直和重新走位。
            int limit = Math.Max(full, 60);
            Assert.IsTrue(RunToCharge(r, limit - 1),
                "起手被打断不算使用过，头目不得重新等满冷却：打断后 " + limit + " 步内没有再次冲撞");
        }

        private struct Frame
        {
            public int Step;
            public FighterView Boss, Player;
            public int NewHits;
        }

        /// <summary>记录多次冲撞的全过程（含开始前一步）。</summary>
        private static List<List<Frame>> RecordCharges(Run r, int steps, Func<int, Buttons> input)
        {
            var charges = new List<List<Frame>>();
            List<Frame> current = null;
            var prev = new Frame { Step = r.N, Boss = r.F(1), Player = r.P };
            for (int i = 0; i < steps && r.Sim.Phase == Phase.Playing; i++)
            {
                int before = r.Hits.Count;
                r.Step(input(i));
                var frame = new Frame { Step = r.N, Boss = r.F(1), Player = r.P };
                frame.NewHits = r.Hits.Skip(before).Count(h => h.E.AttackerId == 1 && h.E.Move == Move.Charge);
                if (frame.Boss.Move == Move.Charge)
                {
                    if (current == null || (frame.Boss.State == FighterState.Startup && frame.Boss.StateStep == 1))
                    {
                        current = new List<Frame> { prev };
                        charges.Add(current);
                    }
                    current.Add(frame);
                }
                else current = null;
                prev = frame;
            }
            return charges;
        }

        [Test]
        public void Charge_Startup24_Active20Moving180_Recovery40()
        {
            var r = Jabbed(75);
            var charges = RecordCharges(r, 2500, Idle).Where(c => c.Count >= 85).ToList();
            Assert.IsNotEmpty(charges, "没有观察到一次完整的冲撞（起手 24 + 命中 20 + 收招 40）");
            foreach (var c in charges)
            {
                Assert.AreEqual(85, c.Count, "冲撞总长应为 84 步");
                var first = c[1];
                if (first.Boss.X != first.Player.X)
                    Assert.AreEqual(Math.Sign(first.Player.X - first.Boss.X), first.Boss.Facing, "冲撞应朝向玩家");
                for (int i = 1; i <= 84; i++)
                {
                    var b = c[i].Boss;
                    var state = i <= 24 ? FighterState.Startup : i <= 44 ? FighterState.Active : FighterState.Recovery;
                    int stateStep = i <= 24 ? i : i <= 44 ? i - 24 : i - 44;
                    Assert.AreEqual(state + "/" + stateStep, b.State + "/" + b.StateStep, "冲撞第 " + i + " 步");
                    if (state == FighterState.Active)
                    {
                        int want = Math.Max(0, Math.Min(20000, c[i - 1].Boss.X + 180 * b.Facing));
                        Assert.AreEqual(want, b.X, "命中段第 " + stateStep + " 步应向朝向移动 180");
                    }
                }
            }
        }

        [Test]
        public void Charge_HitsOnEntry_Damage18_Knockdown_OncePerCharge()
        {
            var r = Jabbed(75);
            var charges = RecordCharges(r, 4000, Idle);
            int hitCount = 0;
            foreach (var c in charges)
            {
                Assert.LessOrEqual(c.Sum(f => f.NewHits), 1, "一次冲撞最多命中一次");
                int firstIn = -1;
                for (int i = 1; i < c.Count; i++)
                {
                    var f = c[i];
                    if (f.Boss.State != FighterState.Active) continue;
                    int rel = (f.Player.X - f.Boss.X) * f.Boss.Facing;
                    bool protectedBefore = c[i - 1].Player.State == FighterState.Down;
                    if (rel >= 0 && rel <= 700 && Math.Abs(f.Player.Z - f.Boss.Z) <= 400 && !f.Player.Invulnerable && !protectedBefore)
                    {
                        firstIn = i;
                        break;
                    }
                    if (f.NewHits > 0) { firstIn = i; break; }
                }
                int hitAt = c.FindIndex(f => f.NewHits > 0);
                if (hitAt >= 0)
                {
                    hitCount++;
                    var h = r.Hits.First(x => x.At == c[hitAt].Step && x.E.Move == Move.Charge);
                    Assert.AreEqual(18, h.E.Damage);
                    Assert.AreEqual(0, h.E.TargetId);
                    Assert.AreEqual(FighterState.Down, c[hitAt].Player.State, "冲撞应击倒");
                    var p = c[hitAt];
                    int rel = (p.Player.X - p.Boss.X) * p.Boss.Facing;
                    Assert.That(rel, Is.InRange(-180, 700), "冲撞命中距离超过 700");
                    Assert.LessOrEqual(Math.Abs(p.Player.Z - p.Boss.Z), 400);
                }
                else if (firstIn >= 0 && firstIn < c.Count - 1)
                {
                    Assert.Fail("第 " + c[firstIn].Step + " 步玩家已在冲撞范围内却没有命中");
                }
            }
            if (hitCount == 0) Assert.Inconclusive("站着不动的玩家从未被冲撞打中（观察到 " + charges.Count + " 次冲撞），伤害与击倒无法检验");
        }

        [Test]
        public void PlayerKnockdown_Down40_Protected30_CanActDuringProtection()
        {
            var r = Jabbed(75);
            int h = -1;
            for (int i = 0; i < 4000 && h < 0; i++)
            {
                r.Step();
                if (r.Hits.Any(x => x.At == r.N && x.E.Move == Move.Charge)) h = r.N;
            }
            if (h < 0) Assert.Inconclusive("4000 步内没有观察到冲撞命中，玩家倒地与起身保护无法检验");
            for (int k = 1; k <= 40; k++)
            {
                Assert.AreEqual(FighterState.Down, r.P.State, "玩家倒地第 " + k + " 步");
                Assert.AreEqual(k, r.P.StateStep);
                Assert.IsTrue(r.P.Invulnerable);
                if (k < 40) r.Step(k % 2 == 0 ? Buttons.Punch | Buttons.Right : Buttons.None);
            }
            int hpAfter = r.P.Hp;
            r.Step(Buttons.Punch);
            r.ExpectState(0, FighterState.Startup, Move.Jab1, 1, "起身后即可行动");
            for (int k = 1; k <= 30; k++)
            {
                Assert.IsTrue(r.P.Invulnerable, "起身保护第 " + k + " 步（出招不取消保护）");
                Assert.AreEqual(hpAfter, r.P.Hp);
                if (k < 30) r.Step();
            }
            r.Step();
            // 这一步若刚好又被击倒，无敌来自新的倒地。
            Assert.IsTrue(!r.P.Invulnerable || r.P.State == FighterState.Down, "起身保护应恰好 30 步");
        }
    }
}
