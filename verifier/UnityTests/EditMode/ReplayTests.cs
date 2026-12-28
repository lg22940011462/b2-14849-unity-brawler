using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AlleyDock.Core;
using NUnit.Framework;

namespace AlleyDock.Verifier
{
    /// <summary>数据驱动回放：verifier/replays/*.json。格式见 verifier/replays/README.md。</summary>
    public class ReplayTests
    {
        private static string ReplayDir()
        {
            var dir = Environment.GetEnvironmentVariable("ALLEYDOCK_VERIFIER_REPLAYS");
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) return dir;
#if UNITY_EDITOR
            var assets = UnityEngine.Application.dataPath;
            foreach (var rel in new[] { "VerifierTests/replays", "../../verifier/replays" })
            {
                var candidate = Path.GetFullPath(Path.Combine(assets, rel));
                if (Directory.Exists(candidate)) return candidate;
            }
#endif
            return null;
        }

        public static IEnumerable<TestCaseData> Files()
        {
            var dir = ReplayDir();
            var files = dir == null ? new string[0] : Directory.GetFiles(dir, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
            if (files.Length == 0)
            {
                yield return new TestCaseData("").SetName("Replay_MissingFiles");
                yield break;
            }
            foreach (var f in files)
                yield return new TestCaseData(f).SetName("Replay_" + Path.GetFileNameWithoutExtension(f));
        }

        private static Dictionary<string, object> Obj(object o) { return (Dictionary<string, object>)o; }
        private static List<object> Arr(object o) { return (List<object>)o; }
        private static int Int(Dictionary<string, object> d, string key) { return (int)d[key]; }
        private static int Int(Dictionary<string, object> d, string key, int fallback)
        {
            object v;
            return d.TryGetValue(key, out v) ? (int)v : fallback;
        }

        private static T Parse<T>(object s) { return (T)Enum.Parse(typeof(T), (string)s); }

        private static Scenario BuildScenario(Dictionary<string, object> s)
        {
            if (s.ContainsKey("campaign")) return Scenario.Campaign();
            var p = Obj(s["player"]);
            var enemies = Arr(s["enemies"]).Select(Obj).Select(e => new EnemySpawn(
                Parse<FighterKind>(e["kind"]), Int(e, "x"), Int(e, "z"),
                e.ContainsKey("passive") && (bool)e["passive"],
                e.ContainsKey("hp") ? (int?)Int(e, "hp") : null)).ToArray();
            return Scenario.Custom(Int(p, "x"), Int(p, "z"), Int(p, "facing"), Int(p, "hp"), enemies);
        }

        /// <summary>"step -> 按住的键"：从该步起保持到下一个键。步号从 1 开始。</summary>
        private static Buttons[] BuildInput(Dictionary<string, object> input, int steps)
        {
            var result = new Buttons[steps];
            var held = Buttons.None;
            for (int step = 1; step <= steps; step++)
            {
                object v;
                if (input.TryGetValue(step.ToString(), out v)) held = Parse<Buttons>(v);
                result[step - 1] = held;
            }
            return result;
        }

        [TestCaseSource("Files")]
        public void Replay(string path)
        {
            Assert.IsNotEmpty(path, "找不到回放文件（环境变量 ALLEYDOCK_VERIFIER_REPLAYS）");
            var doc = Obj(MiniJson.Parse(File.ReadAllText(path)));
            int steps = Int(doc, "steps");
            var input = BuildInput(Obj(doc["input"]), steps);
            var expect = Obj(doc["expect"]);
            var facts = Arr(expect["at"]).Select(Obj).ToList();
            var r = new Run(new Simulation(BuildScenario(Obj(doc["scenario"]))));
            for (int step = 1; step <= steps; step++)
            {
                r.Step(input[step - 1]);
                foreach (var f in facts.Where(f => Int(f, "step") == step)) Check(r, f, step);
            }
            var want = Arr(expect["hits"]).Select(Obj).Select(h =>
                "步" + Int(h, "step") + " " + Int(h, "attacker") + "->" + Int(h, "target") + " " + (string)h["move"] + " " + Int(h, "damage"));
            // 同一步内多条命中的先后没有规定：按步号、攻击者、目标排序后比较。
            var got = r.Hits.OrderBy(h => h.At).ThenBy(h => h.E.AttackerId).ThenBy(h => h.E.TargetId).Select(h => h.ToString());
            Assert.AreEqual(string.Join("; ", want), string.Join("; ", got), "命中列表");

            var final = Snap.All(r.Sim) + Snap.Hits(r.Sim);
            foreach (double dt in new[] { 1.0 / 60, 1.0 / 144, 1.0 / 97 })
            {
                var sim = new Simulation(BuildScenario(Obj(doc["scenario"])));
                var driver = new FrameDriver(sim);
                for (int f = 0; f < steps * 4 && sim.StepCount < steps; f++) driver.Advance(dt, input[sim.StepCount]);
                Assert.AreEqual(final, Snap.All(sim) + Snap.Hits(sim), "帧间隔 " + dt + " 经 FrameDriver 推进的结果不同");
            }
        }

        private static void Check(Run r, Dictionary<string, object> f, int step)
        {
            string at = "第 " + step + " 步";
            if (f.ContainsKey("phase")) Assert.AreEqual(Parse<Phase>(f["phase"]), r.Sim.Phase, at + " phase");
            if (f.ContainsKey("district")) Assert.AreEqual(Int(f, "district"), r.Sim.District, at + " district");
            if (!f.ContainsKey("id")) return;
            var v = r.F(Int(f, "id"));
            string who = at + " 角色 " + v.Id + " ";
            if (f.ContainsKey("state")) Assert.AreEqual(Parse<FighterState>(f["state"]), v.State, who + "state");
            if (f.ContainsKey("move")) Assert.AreEqual(Parse<Move>(f["move"]), v.Move, who + "move");
            if (f.ContainsKey("stateStep")) Assert.AreEqual(Int(f, "stateStep"), v.StateStep, who + "stateStep");
            if (f.ContainsKey("x")) Assert.AreEqual(Int(f, "x"), v.X, who + "x");
            if (f.ContainsKey("z")) Assert.AreEqual(Int(f, "z"), v.Z, who + "z");
            if (f.ContainsKey("facing")) Assert.AreEqual(Int(f, "facing"), v.Facing, who + "facing");
            if (f.ContainsKey("hp")) Assert.AreEqual(Int(f, "hp", 0), v.Hp, who + "hp");
            if (f.ContainsKey("invulnerable")) Assert.AreEqual((bool)f["invulnerable"], v.Invulnerable, who + "invulnerable");
        }
    }
}
