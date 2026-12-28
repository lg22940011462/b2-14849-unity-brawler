using System;
using System.Collections.Generic;

namespace AlleyDock.Core
{
    /// <summary>战斗模拟。</summary>
    public sealed partial class Simulation
    {
        private readonly Scenario _scenario;
        private readonly List<Fighter> _fighters = new List<Fighter>();
        private readonly List<HitEvent> _hits = new List<HitEvent>();
        private readonly IReadOnlyList<HitEvent> _hitsView;
        private IReadOnlyList<FighterView> _snapshot;
        private Buttons _previous;
        private double _clock;

        public Simulation(Scenario scenario)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _hitsView = _hits.AsReadOnly();
            District = 1;
            Phase = Phase.Playing;
            _fighters.Add(NewPlayer());
            SpawnDistrict();
        }

        public int StepCount { get; private set; }
        public Phase Phase { get; private set; }
        public int District { get; private set; }

        public IReadOnlyList<FighterView> Fighters
        {
            get
            {
                if (_snapshot != null) return _snapshot;
                var views = new FighterView[_fighters.Count];
                for (var i = 0; i < views.Length; i++) views[i] = new FighterView(_fighters[i]);
                return _snapshot = Array.AsReadOnly(views);
            }
        }

        public IReadOnlyList<HitEvent> Hits => _hitsView;

        private Fighter Player => _fighters[0];

        public void Restart()
        {
            StepCount = 0;
            _clock = 0;
            Phase = Phase.Playing;
            District = 1;
            _previous = Buttons.None;
            _hits.Clear();
            _fighters[0] = NewPlayer();
            _snapshot = null;
        }

        private Fighter NewPlayer()
        {
            var player = new Fighter
            {
                Id = 0,
                Kind = FighterKind.Player,
                X = _scenario.PlayerX,
                Z = _scenario.PlayerZ,
                Facing = _scenario.PlayerFacing,
                Hp = Math.Max(0, _scenario.PlayerHp),
                MaxHp = Math.Max(Rules.PlayerMaxHp, _scenario.PlayerHp),
            };
            player.Enter(player.Hp > 0 ? FighterState.Idle : FighterState.Dead);
            return player;
        }

        public void Step(Buttons held)
        {
            if (Phase != Phase.Playing) return;
            Animate(1.0, held);
            CheckSwings();
            UpdateFlow();
        }

        internal void Tick(double frames, Buttons held)
        {
            if (Phase != Phase.Playing) return;
            Animate(frames, held);
            CheckImpacts();
            UpdateFlow();
        }

        private void Animate(double steps, Buttons held)
        {
            var pressed = held & ~_previous;
            _previous = held;
            _clock += steps;
            StepCount = (int)(_clock + 1e-6);
            _snapshot = null;

            foreach (var fighter in _fighters)
            {
                fighter.Tick(steps);
                if (fighter.Cooldown > 0) fighter.Cooldown -= steps;
            }
            ControlPlayer(held, pressed, steps);
            ControlEnemies(steps);
            foreach (var fighter in _fighters) ApplyMotion(fighter, steps);
        }

        private void ControlPlayer(Buttons held, Buttons pressed, double steps)
        {
            var player = Player;
            if (!player.Free) return;

            var dx = Axis(held, Buttons.Right, Buttons.Left);
            var dz = Axis(held, Buttons.Up, Buttons.Down);
            if (dx != 0) player.Facing = dx;

            if ((pressed & Buttons.Dodge) != 0)
            {
                player.Enter(FighterState.Dodge);
                player.DodgeDirection = dx != 0 ? dx : -player.Facing;
            }
            else if ((pressed & Buttons.Grab) != 0) player.StartMove(Move.Throw);
            else if ((pressed & Buttons.Kick) != 0) player.StartMove(Move.Heavy);
            else if ((pressed & Buttons.Punch) != 0) player.StartMove(Move.Jab1);
            else
            {
                player.X = Rules.Clamp(player.X + Scaled(dx * Rules.PlayerSpeedX, steps), 0, Rules.MaxX);
                player.Z = Rules.Clamp(player.Z + Scaled(dz * Rules.PlayerSpeedZ, steps), 0, Rules.MaxZ);
                player.SettleFree(dx != 0 || dz != 0, steps);
            }
        }

        private static int Scaled(int perStep, double steps) => (int)Math.Round(perStep * steps);

        private static int Axis(Buttons held, Buttons positive, Buttons negative) =>
            ((held & positive) != 0 ? 1 : 0) - ((held & negative) != 0 ? 1 : 0);

        private static void ApplyMotion(Fighter f, double steps)
        {
            if (f.State == FighterState.Dodge)
                f.X = Rules.Clamp(f.X + Scaled(f.DodgeDirection * Rules.DodgeSpeed, steps), 0, Rules.MaxX);
        }

        private readonly struct Contact
        {
            public readonly Fighter Attacker, Target;
            public readonly Move Move;
            public readonly MoveSpec Spec;

            public Contact(Fighter attacker, Fighter target)
            {
                Attacker = attacker;
                Target = target;
                Move = attacker.Move;
                Spec = Rules.Spec(attacker.Kind, attacker.Move);
            }
        }

        private readonly List<Contact> _contacts = new List<Contact>();

        private void CheckSwings()
        {
            _contacts.Clear();
            foreach (var attacker in _fighters)
            {
                if (attacker.State != FighterState.Active) continue;
                if (attacker.Move == Move.Throw && attacker.Struck.Count > 0) continue;
                Collect(attacker, attacker.Struck);
            }
            foreach (var contact in _contacts) Apply(contact);
        }

        private void CheckImpacts()
        {
            _contacts.Clear();
            foreach (var attacker in _fighters)
            {
                if (attacker.State != FighterState.Active || (int)attacker.Elapsed != 1) continue;
                Collect(attacker, null);
            }
            foreach (var contact in _contacts) Apply(contact);
        }

        private void Collect(Fighter attacker, HashSet<int> already)
        {
            Fighter nearest = null;
            var best = int.MaxValue;
            foreach (var target in _fighters)
            {
                if (!CanHit(attacker, target) || (already != null && already.Contains(target.Id))) continue;
                if (attacker.Move != Move.Throw)
                {
                    _contacts.Add(new Contact(attacker, target));
                    continue;
                }
                var distance = Math.Abs(target.X - attacker.X);
                if (distance >= best) continue;
                best = distance;
                nearest = target;
            }
            if (nearest != null) _contacts.Add(new Contact(attacker, nearest));
        }

        private static bool CanHit(Fighter attacker, Fighter target)
        {
            if ((attacker.Kind == FighterKind.Player) == (target.Kind == FighterKind.Player)) return false;
            if (target.Invulnerable) return false;
            var ahead = (target.X - attacker.X) * attacker.Facing;
            return ahead >= 0 && ahead <= Rules.Spec(attacker.Kind, attacker.Move).Range;
        }

        private void Apply(Contact contact)
        {
            var target = contact.Target;
            var spec = contact.Spec;
            contact.Attacker.Struck.Add(target.Id);
            _hits.Add(new HitEvent(StepCount, contact.Attacker.Id, target.Id, contact.Move, spec.Damage));

            if (!target.Alive) return;
            target.Hp = Math.Max(0, target.Hp - spec.Damage);
            if (target.Hp == 0) target.Enter(FighterState.Dead);
            else
            {
                target.StunSteps = spec.Stun;
                target.Enter(FighterState.Hitstun);
            }
        }

        private void UpdateFlow()
        {
            var player = Player;
            if (!player.Alive)
            {
                Phase = Phase.Defeat;
                return;
            }
            for (var i = 1; i < _fighters.Count; i++)
                if (_fighters[i].Alive) return;

            if (District >= _scenario.Districts.Count)
            {
                Phase = Phase.Victory;
                return;
            }
            if (player.X < Rules.ExitX) return;

            District++;
            player.X = Rules.EntryX;
            player.Z = Rules.EntryZ;
            player.Facing = 1;
            player.Hp = Math.Min(player.MaxHp, player.Hp + Rules.DistrictHeal);
            player.Struck.Clear();
            player.Enter(FighterState.Idle);
            _fighters.RemoveRange(1, _fighters.Count - 1);
            SpawnDistrict();
        }

        private void SpawnDistrict()
        {
            var spawns = _scenario.Districts[District - 1];
            for (var i = 0; i < spawns.Length; i++)
            {
                var spawn = spawns[i];
                var spec = Rules.Kind(spawn.Kind);
                var enemy = new Fighter
                {
                    Id = i + 1,
                    Kind = spawn.Kind,
                    X = Rules.Clamp(spawn.X, 0, Rules.MaxX),
                    Z = Rules.Clamp(spawn.Z, 0, Rules.MaxZ),
                    Hp = Math.Max(0, spawn.Hp ?? spec.MaxHp),
                    MaxHp = Math.Max(spec.MaxHp, spawn.Hp ?? 0),
                    Passive = spawn.Passive,
                    Cooldown = 45 + i * 30,
                };
                enemy.Facing = _fighters[0].X >= enemy.X ? 1 : -1;
                enemy.Enter(enemy.Hp > 0 ? FighterState.Idle : FighterState.Dead);
                _fighters.Add(enemy);
            }
            _snapshot = null;
        }
    }
}
