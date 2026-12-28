using System.Collections.Generic;
using AlleyDock.Core;
using UnityEngine;

namespace AlleyDock.Game
{
    /// <summary>按名字播放合成音效；根据快照变化决定什么时候响。</summary>
    public sealed class Sound
    {
        private readonly AudioSource _effects, _rain;
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<int, (FighterState state, Move move)> _previous = new Dictionary<int, (FighterState, Move)>();

        public Sound(GameObject owner, IEnumerable<AudioClip> clips)
        {
            foreach (var clip in clips)
                if (clip != null) _clips[clip.name] = clip;
            _effects = owner.AddComponent<AudioSource>();
            _rain = owner.AddComponent<AudioSource>();
            _effects.playOnAwake = _rain.playOnAwake = false;
            _rain.loop = true;
            _rain.volume = .35f;
            if (_clips.TryGetValue("rain", out var rain))
            {
                _rain.clip = rain;
                _rain.Play();
            }
        }

        public void Play(string name, float volume = 1f)
        {
            if (_clips.TryGetValue(name, out var clip)) _effects.PlayOneShot(clip, volume);
        }

        public void Reset() => _previous.Clear();

        public void OnHit(in HitEvent hit, in FighterView target)
        {
            if (target.State == FighterState.Dead) Play("ko");
            if (hit.Move == Move.Throw) Play("throw");
            else if (hit.Move == Move.Jab3 || hit.Move == Move.Charge) Play("knockdown");
            else Play(hit.Damage >= 10 ? "hit_heavy" : "hit_light");
            if (target.Id == 0) Play("hurt", .7f);
        }

        /// <summary>出招、闪避、蓄力等起始瞬间的声音。</summary>
        public void Observe(IReadOnlyList<FighterView> fighters)
        {
            foreach (var f in fighters)
            {
                _previous.TryGetValue(f.Id, out var last);
                var now = (f.State, f.Move);
                _previous[f.Id] = now;
                if (last == (f.State, f.Move)) continue;
                if (f.Move == Move.Charge && f.State == FighterState.Startup) Play("warning");
                else if (f.Move == Move.Charge && f.State == FighterState.Active) Play("charge");
                else if (f.State == FighterState.Startup && f.Id == 0) Play("swing", .7f);
                else if (f.State == FighterState.Active && f.Id != 0) Play("enemy_swing", .8f);
                else if (f.State == FighterState.Dodge) Play("dodge");
            }
        }
    }
}
