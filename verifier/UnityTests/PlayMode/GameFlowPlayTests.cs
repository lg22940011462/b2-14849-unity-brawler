using System;
using System.Collections;
using System.Linq;
using AlleyDock.Core;
using AlleyDock.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif
using Object = UnityEngine.Object;

namespace AlleyDock.Verifier
{
    /// <summary>场景与 GameRoot 流程（第 9 节、R1.1、R8.1）。画面内容由 rubric 人工评判。</summary>
    public class GameFlowPlayTests
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private GameRoot _game;
        private int _frameRate, _vsync;

        [SetUp]
        public void SaveSettings()
        {
            _frameRate = Application.targetFrameRate;
            _vsync = QualitySettings.vSyncCount;
        }

        [TearDown]
        public void RestoreSettings()
        {
            Application.targetFrameRate = _frameRate;
            QualitySettings.vSyncCount = _vsync;
            Time.timeScale = 1f;
            if (_game != null) _game.SetVirtualInput(null);
        }

        private static GameRoot[] Roots()
        {
            return Resources.FindObjectsOfTypeAll<GameRoot>().Where(g => g.gameObject.scene.IsValid()).ToArray();
        }

        private IEnumerator Load()
        {
            foreach (var old in Roots()) Object.Destroy(old.gameObject);
            yield return null;
#if UNITY_EDITOR
            var op = EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            Assert.IsNotNull(op, "无法加载场景 " + ScenePath);
            while (!op.isDone) yield return null;
#else
            Assert.Fail("PlayMode 验收需在编辑器中运行");
#endif
            for (int i = 0; i < 5; i++) yield return null;
            var roots = Roots();
            Assert.AreEqual(1, roots.Length, "场景中应有一个 GameRoot");
            _game = roots[0];
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("等待超时：" + what);
                yield return null;
            }
        }

        private IEnumerator LoadAndStart()
        {
            yield return Load();
            _game.SetVirtualInput(Buttons.None);
            _game.StartGame();
            yield return WaitUntil(() => _game.Screen == "Playing", 5, "StartGame 后应为 Playing");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Scene_Loads_ShowsTitle()
        {
            yield return Load();
            Assert.AreEqual("Title", _game.Screen);
            Assert.IsNotNull(_game.Simulation);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator StartGame_EntersPlaying_AndSimulationAdvances()
        {
            yield return LoadAndStart();
            var sim = _game.Simulation;
            Assert.AreEqual(Phase.Playing, sim.Phase);
            Assert.AreEqual(1, sim.District);
            Assert.AreEqual(100, sim.Fighters[0].Hp);
            int before = sim.StepCount;
            yield return WaitUntil(() => _game.Simulation.StepCount >= before + 30, 10, "游戏中步数应增长");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Pause_FreezesSimulation_AndResumes()
        {
            yield return LoadAndStart();
            yield return WaitSeconds(0.3f);
            _game.TogglePause();
            yield return null;
            Assert.AreEqual("Paused", _game.Screen);
            var sim = _game.Simulation;
            int steps = sim.StepCount;
            var p = sim.Fighters[0];
            _game.SetVirtualInput(Buttons.Right);
            yield return WaitSeconds(0.7f);
            Assert.AreEqual(steps, _game.Simulation.StepCount, "暂停时不应推进");
            Assert.AreEqual(p.X, _game.Simulation.Fighters[0].X);
            _game.SetVirtualInput(Buttons.None);
            _game.TogglePause();
            yield return null;
            Assert.AreEqual("Playing", _game.Screen);
            yield return WaitUntil(() => _game.Simulation.StepCount >= steps + 20, 10, "继续后步数应增长");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator VirtualInput_MovesPlayer()
        {
            yield return LoadAndStart();
            var start = _game.Simulation.Fighters[0];
            _game.SetVirtualInput(Buttons.Right);
            yield return WaitUntil(() => _game.Simulation.Fighters[0].X >= start.X + 600, 10, "按住右键玩家应右移");
            _game.SetVirtualInput(Buttons.Up);
            var mid = _game.Simulation.Fighters[0];
            yield return WaitUntil(() => _game.Simulation.Fighters[0].Z >= mid.Z + 200, 10, "按住上键玩家应向纵深移动");
            _game.SetVirtualInput(Buttons.None);
            yield return null;
            yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RestartGame_ResetsToInitialState()
        {
            yield return LoadAndStart();
            _game.SetVirtualInput(Buttons.Right);
            yield return WaitSeconds(0.8f);
            _game.TogglePause();
            yield return null;
            _game.SetVirtualInput(Buttons.None);
            _game.RestartGame();
            Assert.Less(_game.Simulation.StepCount, 5, "重开后步数应归零");
            var p = _game.Simulation.Fighters[0];
            Assert.AreEqual(1000, p.X);
            Assert.AreEqual(1500, p.Z);
            Assert.AreEqual(100, p.Hp);
            Assert.AreEqual(1, _game.Simulation.District);
            Assert.AreEqual(Phase.Playing, _game.Simulation.Phase);
            yield return null;
            Assert.AreEqual("Playing", _game.Screen);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Defeat_ShowsResult_ThenRestart()
        {
            yield return LoadAndStart();
            var sim = _game.Simulation;
            // 用公开的 Step 快进到残血，最后几下由游戏自己推进，画面应进入结算。
            for (int i = 0; i < 30000 && sim.Phase == Phase.Playing && sim.Fighters[0].Hp > 12; i++) sim.Step(Buttons.None);
            Assert.AreEqual(Phase.Playing, sim.Phase);
            yield return WaitUntil(() => _game.Simulation.Phase == Phase.Defeat, 60, "残血站着不动应失败");
            yield return WaitUntil(() => _game.Screen == "Result", 15, "失败后应进入结算画面 Result");
            _game.RestartGame();
            yield return null;
            yield return null;
            Assert.AreEqual("Playing", _game.Screen);
            Assert.AreEqual(Phase.Playing, _game.Simulation.Phase);
            Assert.AreEqual(100, _game.Simulation.Fighters[0].Hp);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator FixedStep_60PerSecond_AtDifferentFrameRates()
        {
            yield return LoadAndStart();
            foreach (int fps in new[] { 30, 144 })
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = fps;
                for (int i = 0; i < 20; i++) yield return null;
                _game.RestartGame();
                for (int i = 0; i < 5; i++) yield return null;
                int s0 = _game.Simulation.StepCount;
                double scaled = 0, unscaled = 0;
                float end = Time.realtimeSinceStartup + 2f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    scaled += Time.deltaTime;
                    unscaled += Time.unscaledDeltaTime;
                }
                int got = _game.Simulation.StepCount - s0;
                double a = scaled * 60, b = unscaled * 60;
                bool ok = Math.Abs(got - a) <= 3 + a * 0.02 || Math.Abs(got - b) <= 3 + b * 0.02;
                Assert.IsTrue(ok, "目标 " + fps + " 帧：经过 " + scaled.ToString("0.00") + " 秒应约 " + a.ToString("0") + " 步，实际 " + got);
            }
        }
    }
}
