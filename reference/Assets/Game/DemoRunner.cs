using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AlleyDock.Core;
using UnityEngine;

namespace AlleyDock.Game
{
    /// <summary>命令行 -demo &lt;目录&gt;：自动玩家只靠按键打完全程，沿途截图并写 result.json 后退出。</summary>
    public sealed class DemoRunner : MonoBehaviour
    {
        private const float TimeoutSeconds = 170f;

        [Serializable]
        private sealed class DistrictResult
        {
            public int index;
            public int steps;
            public int hpAtEnd;
        }

        [Serializable]
        private sealed class DemoResult
        {
            public string outcome;
            public int hp;
            public int totalSteps;
            public List<DistrictResult> districts = new List<DistrictResult>();
        }

        private readonly AutoPlayer _player = new AutoPlayer();
        private readonly DemoResult _result = new DemoResult();
        private string _directory;
        private GameRoot _game;
        private int _district = 1, _districtStart, _lastHp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-demo");
            if (i < 0) return;
            if (i + 1 >= args.Length)
            {
                Debug.LogError("-demo 需要一个输出目录");
                Application.Quit(2);
                return;
            }
            var runner = new GameObject("DemoRunner").AddComponent<DemoRunner>();
            runner._directory = args[i + 1];
        }

        private void Awake() => Application.logMessageReceived += FailOnException;

        private void OnDestroy() => Application.logMessageReceived -= FailOnException;

        private static void FailOnException(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) Application.Quit(1);
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup < TimeoutSeconds) return;
            Debug.LogError("demo timed out");
            Application.Quit(3);
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            _directory = Path.GetFullPath(_directory);
            Directory.CreateDirectory(_directory);
            _game = FindAnyObjectByType<GameRoot>();

            // 等窗口尺寸和字体稳定
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Capture("1-title.png");

            // 一帧一步，按 60 帧播放
            Application.targetFrameRate = 60;
            _game.Pilot = NextKeys;
            _game.StartGame();

            var shots = new bool[3];
            var names = new[] { "2-district1.png", "3-district2.png", "4-boss.png" };
            var simulation = _game.Simulation;
            while (_game.Screen != "Result")
            {
                yield return null;
                Track(simulation);
                var fighters = simulation.Fighters;
                var hits = simulation.Hits;
                var fresh = hits.Count > 0 && simulation.StepCount - hits[hits.Count - 1].Step <= 2;
                var alive = 0;
                var charging = false;
                var bossWeak = false;
                for (var i = 1; i < fighters.Count; i++)
                {
                    if (fighters[i].State != FighterState.Dead) alive++;
                    charging |= fighters[i].Move == Move.Charge && fighters[i].State == FighterState.Startup && fighters[i].StateStep >= 16;
                    bossWeak |= fighters[i].Kind == FighterKind.Boss && fighters[i].Hp < 40;
                }

                // 优先挑有看点的瞬间；等不到就在街区进行较久时直接截当时的画面。
                // 头目那张要拍到冲撞预兆，只有头目快倒了或久等不冲才放弃。
                var index = simulation.District - 1;
                if (shots[index] || _game.Screen != "Playing") continue;
                var age = simulation.StepCount - _districtStart;
                var good = index == 0 ? fresh && alive >= 2 && age > 150
                    : index == 1 ? fresh && alive >= 3 && age > 150
                    : charging;
                var giveUp = index == 2 ? bossWeak || age >= 900 : age >= 420;
                if (!good && !giveUp) continue;
                shots[index] = true;
                yield return Capture(names[index]);
            }

            // 某一段结束得太快没截到时，用结束画面补上，保证五张图齐全
            for (var i = 0; i < shots.Length; i++)
                if (!shots[i]) yield return Capture(names[i]);

            _result.districts.Add(new DistrictResult
            {
                index = _district,
                steps = simulation.StepCount - _districtStart,
                hpAtEnd = simulation.Fighters[0].Hp,
            });
            _result.outcome = simulation.Phase.ToString();
            _result.hp = simulation.Fighters[0].Hp;
            _result.totalSteps = simulation.StepCount;

            yield return new WaitForSecondsRealtime(1.2f);
            yield return Capture("5-result.png");
            File.WriteAllText(Path.Combine(_directory, "result.json"), JsonUtility.ToJson(_result, true));

            Debug.Log($"demo finished: outcome={_result.outcome}");
            Application.Quit(simulation.Phase == Phase.Victory ? 0 : 1);
        }

        private Buttons NextKeys()
        {
            var simulation = _game.Simulation;
            _lastHp = simulation.Fighters[0].Hp;
            return _player.Next(simulation);
        }

        private void Track(Simulation simulation)
        {
            if (simulation.District == _district) return;
            // _lastHp 是换区那一步之前的生命，也就是过场回血前的值
            _result.districts.Add(new DistrictResult { index = _district, steps = simulation.StepCount - _districtStart, hpAtEnd = _lastHp });
            _district = simulation.District;
            _districtStart = simulation.StepCount;
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(_directory, name), texture.EncodeToPNG());
            Destroy(texture);
        }
    }
}
