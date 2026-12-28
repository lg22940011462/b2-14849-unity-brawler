using System;

namespace AlleyDock.Core
{
    /// <summary>正式游戏经由它推进模拟。</summary>
    public sealed class FrameDriver
    {
        private readonly Simulation _simulation;

        public FrameDriver(Simulation simulation)
        {
            _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        }

        public void Advance(double deltaSeconds, Buttons held)
        {
            if (!(deltaSeconds > 0) || double.IsInfinity(deltaSeconds)) return;
            _simulation.Tick(deltaSeconds * 60.0, held);
        }
    }
}
