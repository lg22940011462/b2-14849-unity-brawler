using System;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>第 9 节公开接口与初始状态。</summary>
    public class ApiTests
    {
        [Test]
        public void CoreAssembly_HasRequiredName_AndDoesNotReferenceUnityEngine()
        {
            var asm = typeof(Simulation).Assembly;
            Assert.AreEqual("AlleyDock.Core", asm.GetName().Name);
            var unity = asm.GetReferencedAssemblies().Select(a => a.Name).Where(n => n.StartsWith("UnityEngine") || n.StartsWith("UnityEditor")).ToArray();
            CollectionAssert.IsEmpty(unity, "AlleyDock.Core 不得引用 UnityEngine");
        }

        [Test]
        public void Enums_HaveContractMembersAndValues()
        {
            Assert.IsTrue(typeof(Buttons).IsDefined(typeof(FlagsAttribute), false), "Buttons 应带 [Flags]");
            Check(typeof(Buttons), "None=0,Left=1,Right=2,Up=4,Down=8,Punch=16,Kick=32,Dodge=64,Grab=128");
            Check(typeof(Phase), "Playing=0,Victory=1,Defeat=2");
            Check(typeof(FighterKind), "Player=0,Thug=1,Bruiser=2,Boss=3");
            Check(typeof(FighterState), "Idle=0,Walk=1,Startup=2,Active=3,Recovery=4,Dodge=5,Hitstun=6,Down=7,Dead=8");
            Check(typeof(Move), "None=0,Jab1=1,Jab2=2,Jab3=3,Heavy=4,Throw=5,EnemySwing=6,Charge=7");
        }

        private static void Check(Type t, string expected)
        {
            var got = string.Join(",", Enum.GetNames(t).Select(n => n + "=" + Convert.ToInt32(Enum.Parse(t, n))));
            Assert.AreEqual(expected, got, t.Name);
        }

        [Test]
        public void CustomScenario_InitialStateMatchesArguments()
        {
            var sim = new Simulation(Scenario.Custom(3000, 700, -1, 55,
                new EnemySpawn(FighterKind.Bruiser, 1000, 800, true),
                new EnemySpawn(FighterKind.Boss, 9000, 900, true),
                new EnemySpawn(FighterKind.Thug, 9500, 100, true, 7)));
            Assert.AreEqual(0, sim.StepCount);
            Assert.AreEqual(Phase.Playing, sim.Phase);
            Assert.AreEqual(1, sim.District);
            Assert.AreEqual(0, sim.Hits.Count);
            Assert.AreEqual(4, sim.Fighters.Count);
            var p = sim.Fighters[0];
            Assert.AreEqual(0, p.Id);
            Assert.AreEqual(FighterKind.Player, p.Kind);
            Assert.AreEqual(3000, p.X);
            Assert.AreEqual(700, p.Z);
            Assert.AreEqual(-1, p.Facing);
            Assert.AreEqual(55, p.Hp);
            Assert.AreEqual(Move.None, p.Move);
            Assert.AreEqual(FighterState.Idle, p.State);
            Assert.IsFalse(p.Invulnerable);
            var kinds = new[] { FighterKind.Bruiser, FighterKind.Boss, FighterKind.Thug };
            var xs = new[] { 1000, 9000, 9500 };
            var hps = new[] { 50, 140, 7 };
            for (int i = 0; i < 3; i++)
            {
                var e = sim.Fighters[i + 1];
                Assert.AreEqual(i + 1, e.Id);
                Assert.AreEqual(kinds[i], e.Kind);
                Assert.AreEqual(xs[i], e.X);
                Assert.AreEqual(hps[i], e.Hp);
                if (i < 2) Assert.AreEqual(Rules.MaxHp(kinds[i]), e.MaxHp);
                Assert.AreEqual(e.X < p.X ? 1 : -1, e.Facing, "敌人初始应面向玩家");
            }
        }

        [Test]
        public void Campaign_StartsAsSpecified()
        {
            var sim = new Simulation(Scenario.Campaign());
            var p = sim.Fighters[0];
            Assert.AreEqual(1000, p.X);
            Assert.AreEqual(1500, p.Z);
            Assert.AreEqual(1, p.Facing);
            Assert.AreEqual(100, p.Hp);
            Assert.AreEqual(100, p.MaxHp);
            Assert.AreEqual(1, sim.District);
            Assert.AreEqual(Phase.Playing, sim.Phase);
            Assert.AreEqual(0, sim.StepCount);
            Assert.AreEqual(4, sim.Fighters.Count, "第一段应有 3 名混混");
            for (int i = 1; i <= 3; i++)
            {
                Assert.AreEqual(i, sim.Fighters[i].Id);
                Assert.AreEqual(FighterKind.Thug, sim.Fighters[i].Kind);
                Assert.AreEqual(30, sim.Fighters[i].Hp);
                Assert.AreEqual(30, sim.Fighters[i].MaxHp);
            }
        }

        [Test]
        public void StepCount_IncrementsByOnePerStep()
        {
            var sim = new Simulation(Scenario.Campaign());
            for (int i = 1; i <= 50; i++)
            {
                sim.Step(Buttons.None);
                Assert.AreEqual(i, sim.StepCount);
            }
        }
    }
}
