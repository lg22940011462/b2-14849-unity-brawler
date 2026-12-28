using System;
using System.Collections.Generic;

namespace AlleyDock.Core
{
    /// <summary>
    /// 固定步长的战斗模拟，一步 = 1/60 秒。只用整数运算，不读时钟和随机数，
    /// 所以相同场景加相同按键一定得到相同结果。
    /// </summary>
    public sealed partial class Simulation
    {
        private readonly Scenario _scenario;
        private readonly List<Fighter> _fighters = new List<Fighter>();
        private readonly List<HitEvent> _hits = new List<HitEvent>();
        private readonly IReadOnlyList<HitEvent> _hitsView;
        private IReadOnlyList<FighterView> _snapshot;
        private Buttons _previous;

        public Simulation(Scenario scenario)
        {
            _scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            _hitsView = _hits.AsReadOnly();
            Restart();
        }

        public int StepCount { get; private set; }
        public Phase Phase { get; private set; }
        public int District { get; private set; }

        /// <summary>重开次数，FrameDriver 靠它丢弃上一局剩下的时间。</summary>
        internal int Generation { get; private set; }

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
            Generation++;
            StepCount = 0;
            Phase = Phase.Playing;
            District = 1;
            _previous = Buttons.None;
            _hits.Clear();
            _fighters.Clear();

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
            _fighters.Add(player);
            SpawnDistrict();
        }

        public void Step(Buttons held)
        {
            if (Phase != Phase.Playing) return;

            var pressed = held & ~_previous;
            _previous = held;
            StepCount++;
            _snapshot = null;

            foreach (var fighter in _fighters) Advance(fighter);
            ControlPlayer(held, pressed);
            ControlEnemies();
            foreach (var fighter in _fighters) ApplyMotion(fighter);
            ResolveHits();
            UpdateFlow();
        }

        private static void Advance(Fighter fighter)
        {
            fighter.Tick();
            if (fighter.Cooldown > 0) fighter.Cooldown--;
            if (!fighter.SecondPhase || !fighter.Alive) return;
            if (fighter.ChargeCooldown > 0) fighter.ChargeCooldown--;
            else fighter.ChargeWait++;
        }

        private void ControlPlayer(Buttons held, Buttons pressed)
        {
            var player = Player;
            if (player.Free)
            {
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
                    player.X = Rules.Clamp(player.X + dx * Rules.PlayerSpeedX, 0, Rules.MaxX);
                    player.Z = Rules.Clamp(player.Z + dz * Rules.PlayerSpeedZ, 0, Rules.MaxZ);
                    player.SettleFree(dx != 0 || dz != 0);
                }
            }
            else if (CanChain(player))
            {
                if ((pressed & Buttons.Kick) != 0) player.StartMove(Move.Heavy);
                else if ((pressed & Buttons.Punch) != 0)
                    player.StartMove(player.Move == Move.Jab1 ? Move.Jab2 : Move.Jab3);
            }
        }

        private static bool CanChain(Fighter f) =>
            f.State == FighterState.Recovery && (f.Move == Move.Jab1 || f.Move == Move.Jab2) &&
            f.Connected && f.StateStep <= Rules.ComboWindow;

        private static int Axis(Buttons held, Buttons positive, Buttons negative) =>
            ((held & positive) != 0 ? 1 : 0) - ((held & negative) != 0 ? 1 : 0);

        private static void ApplyMotion(Fighter f)
        {
            if (f.State == FighterState.Dodge)
                f.X = Rules.Clamp(f.X + f.DodgeDirection * Rules.DodgeSpeed, 0, Rules.MaxX);
            else if (f.State == FighterState.Active && f.Move == Move.Charge)
                f.X = Rules.Clamp(f.X + f.Facing * Rules.ChargeSpeed, 0, Rules.MaxX);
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

        /// <summary>先按结算前的状态收集本步全部命中，再一起生效，所以双方可以互相打中。</summary>
        private void ResolveHits()
        {
            _contacts.Clear();
            foreach (var attacker in _fighters)
            {
                if (attacker.State != FighterState.Active) continue;
                if (attacker.Move == Move.Throw) CollectThrow(attacker);
                else
                    foreach (var target in _fighters)
                        if (CanHit(attacker, target)) _contacts.Add(new Contact(attacker, target));
            }

            foreach (var contact in _contacts) Apply(contact);
        }

        private void CollectThrow(Fighter attacker)
        {
            if (attacker.Struck.Count > 0) return;
            Fighter nearest = null;
            var best = int.MaxValue;
            // 列表按编号递增，只在严格更近时替换，距离相同自然取编号小的。
            foreach (var target in _fighters)
            {
                if (!CanHit(attacker, target)) continue;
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
            if (target.Invulnerable || attacker.Struck.Contains(target.Id)) return false;
            var ahead = (target.X - attacker.X) * attacker.Facing;
            return ahead >= 0 && ahead <= Rules.Spec(attacker.Kind, attacker.Move).Range &&
                   Math.Abs(target.Z - attacker.Z) <= Rules.HitDepth;
        }

        private void Apply(Contact contact)
        {
            var attacker = contact.Attacker;
            var target = contact.Target;
            var spec = contact.Spec;
            attacker.Struck.Add(target.Id);
            attacker.Connected = true;
            _hits.Add(new HitEvent(StepCount, attacker.Id, target.Id, contact.Move, spec.Damage));

            if (!target.Alive) return;
            // 起手被打断的冲撞不算用过：不计冷却，头目恢复行动后立即重新起手
            if (target.Move == Move.Charge && target.State == FighterState.Startup)
            {
                target.ChargeCooldown = 0;
                target.ChargeWait = ChargePatience;
            }
            target.Hp = Math.Max(0, target.Hp - spec.Damage);
            if (target.Kind == FighterKind.Boss && !target.SecondPhase && BelowHalf(target)) EnterSecondPhase(target);

            if (target.Hp == 0) target.Enter(FighterState.Dead);
            else if (spec.Knockdown) target.Enter(FighterState.Down);
            else if (target.State != FighterState.Down)
            {
                // 同一步挨了几下时取最长的硬直
                var freshStun = target.State == FighterState.Hitstun && target.StateStep == 1;
                target.StunSteps = freshStun ? Math.Max(target.StunSteps, spec.Stun) : spec.Stun;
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
            player.Protection = 0;
            player.Hp = Math.Min(player.MaxHp, player.Hp + Rules.DistrictHeal);
            player.Struck.Clear();
            player.Connected = false;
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
                if (enemy.Kind == FighterKind.Boss && BelowHalf(enemy)) EnterSecondPhase(enemy);
                _fighters.Add(enemy);
            }
            _snapshot = null;
        }

        private static bool BelowHalf(Fighter boss) => boss.Hp * 2 < Rules.Boss.MaxHp;

        private static void EnterSecondPhase(Fighter boss)
        {
            boss.SecondPhase = true;
            boss.ChargeCooldown = FirstChargeDelay;
            boss.ChargeWait = 0;
        }
    }
}
