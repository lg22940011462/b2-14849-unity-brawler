using System;
using AlleyDock.Core;
using UnityEngine;

namespace AlleyDock.Game
{
    /// <summary>场景里唯一的总控：读键盘、经 FrameDriver 推进模拟、切换界面、驱动画面与声音。</summary>
    public sealed class GameRoot : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private Material paint;
        [SerializeField] private AudioClip[] clips;

        private FrameDriver _driver;
        private WorldView _world;
        private Hud _hud;
        private Sound _sound;
        private Buttons? _virtual;
        private Buttons _latched;
        private int _seenHits;
        private float _clock;

        public Simulation Simulation { get; private set; }
        public string Screen { get; private set; } = "Title";

        /// <summary>演示模式的自动玩家。设置后每个画面帧固定推进一步。</summary>
        internal Func<Buttons> Pilot { get; set; }

        private void Awake()
        {
            QualitySettings.antiAliasing = 4;
            Application.targetFrameRate = Application.platform == RuntimePlatform.WebGLPlayer ? -1 : 120;
            Simulation = new Simulation(Scenario.Campaign());
            _driver = new FrameDriver(Simulation);
            var view = Camera.main;
            _world = new WorldView(transform, view, paint);
            _hud = new Hud(transform, font, StartGame, TogglePause, RestartGame, ShowTitle);
            _sound = new Sound(gameObject, clips ?? new AudioClip[0]);
        }

        public void StartGame()
        {
            BeginRun();
            _sound.Play("ui");
        }

        public void TogglePause()
        {
            if (Screen == "Playing") Screen = "Paused";
            else if (Screen == "Paused") Screen = "Playing";
            else return;
            _latched = Buttons.None;
            _sound.Play("ui");
        }

        public void RestartGame()
        {
            BeginRun();
            _sound.Play("ui");
        }

        public void SetVirtualInput(Buttons? held) => _virtual = held;

        private void ShowTitle()
        {
            BeginRun();
            Screen = "Title";
            _sound.Play("ui");
        }

        private void BeginRun()
        {
            Simulation.Restart();
            _world.Reset();
            _sound.Reset();
            _seenHits = 0;
            _latched = Buttons.None;
            Screen = "Playing";
        }

        private void Update()
        {
            HandleMenuKeys();
            if (Screen == "Playing") Advance();
        }

        private void LateUpdate()
        {
            // 暂停时画面时钟也停住，雨和角色一起定格
            var delta = Screen == "Paused" ? 0f : Time.deltaTime;
            _clock += delta;
            _world.Draw(Simulation, _clock, delta, Screen == "Title");
            _hud.Refresh(Screen, Simulation, _world, _clock, delta);
        }

        private void HandleMenuKeys()
        {
            if (Screen == "Title")
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
                    StartGame();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
            else if (Input.GetKeyDown(KeyCode.R) && (Screen == "Paused" || Screen == "Result")) RestartGame();
        }

        private void Advance()
        {
            var district = Simulation.District;
            var phase = Simulation.Phase;
            if (Pilot != null) _driver.Advance(1.0 / 60.0, Pilot());
            else if (_virtual.HasValue) _driver.Advance(Time.deltaTime, _virtual.Value);
            else
            {
                // 高刷新率下某一帧可能一步都不推进，这一帧的短按要留到下一步。
                _latched |= ReadKeys(Input.GetKeyDown);
                var before = Simulation.StepCount;
                _driver.Advance(Time.deltaTime, ReadKeys(Input.GetKey) | _latched);
                if (Simulation.StepCount != before) _latched = Buttons.None;
            }

            if (Simulation.District != district)
            {
                _world.Reset();
                _sound.Reset();
                _sound.Play("clear");
                // 敌人每段重新编号，上一段剩下的命中不能再按编号画到新敌人身上
                _seenHits = Simulation.Hits.Count;
            }
            ReportHits();
            _sound.Observe(Simulation.Fighters);

            if (Simulation.Phase == Phase.Playing) return;
            Screen = "Result";
            if (phase == Phase.Playing) _sound.Play(Simulation.Phase == Phase.Victory ? "victory" : "defeat");
        }

        private void ReportHits()
        {
            var hits = Simulation.Hits;
            var fighters = Simulation.Fighters;
            for (; _seenHits < hits.Count; _seenHits++)
            {
                var hit = hits[_seenHits];
                var target = fighters[hit.TargetId];
                _world.OnHit(hit, target, _clock);
                _sound.OnHit(hit, target);
            }
        }

        private static Buttons ReadKeys(Func<KeyCode, bool> down)
        {
            var held = Buttons.None;
            if (down(KeyCode.A) || down(KeyCode.LeftArrow)) held |= Buttons.Left;
            if (down(KeyCode.D) || down(KeyCode.RightArrow)) held |= Buttons.Right;
            if (down(KeyCode.W) || down(KeyCode.UpArrow)) held |= Buttons.Up;
            if (down(KeyCode.S) || down(KeyCode.DownArrow)) held |= Buttons.Down;
            if (down(KeyCode.J)) held |= Buttons.Punch;
            if (down(KeyCode.K)) held |= Buttons.Kick;
            if (down(KeyCode.L)) held |= Buttons.Dodge;
            if (down(KeyCode.I)) held |= Buttons.Grab;
            return held;
        }
    }
}
