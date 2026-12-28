using UnityEngine;

namespace AlleyDock.Game
{
    /// <summary>模拟坐标到画面坐标的换算：X 一千毫单位 = 1 个世界单位，纵深压缩成屏幕高度。</summary>
    public static class Stage
    {
        public const float Width = 20f;
        public const float FrontY = -3.15f;
        public const float DepthScale = 0.75f;
        /// <summary>地面与后景的交界线。</summary>
        public const float HorizonY = -0.5f;

        public static Vector2 Ground(float x, float z) => new Vector2(x / 1000f, FrontY + z / 1000f * DepthScale);

        /// <summary>稳定的伪随机数 [0,1)，让雨点和布景不依赖随机状态。</summary>
        public static float Hash(int n)
        {
            var v = Mathf.Sin(n * 127.1f + 311.7f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        public static Color Rgb(int hex, float alpha = 1f) =>
            new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, alpha);
    }
}
