using System;

namespace AlleyDock.Core
{
    /// <summary>把不定长的画面帧时间换算成固定步。正式游戏也只经由它推进。</summary>
    public sealed class FrameDriver
    {
        private const double StepsPerSecond = 60.0;
        /// <summary>容忍浮点累加误差（单位：步），例如 144 帧累加一秒可能得到 59.999999…步。</summary>
        private const double Tolerance = 1e-6;

        private readonly Simulation _simulation;
        private double _pending;
        private int _generation;

        public FrameDriver(Simulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
            _generation = simulation.Generation;
        }

        public void Advance(double deltaSeconds, Buttons held)
        {
            if (_generation != _simulation.Generation)
            {
                _generation = _simulation.Generation;
                _pending = 0;
            }
            if (!(deltaSeconds > 0) || double.IsInfinity(deltaSeconds)) return;

            _pending += deltaSeconds * StepsPerSecond;
            while (_pending >= 1 - Tolerance)
            {
                _pending -= 1;
                _simulation.Step(held);
            }
        }
    }
}
