using UnityEngine;
using static AlleyDock.Game.Stage;

namespace AlleyDock.Game
{
    /// <summary>三段街区的布景与雨。全部用几何图形现画。</summary>
    public static class Backdrop
    {
        private const float Left = -4f, Right = 24f, Top = 6f, Bottom = -6f;

        public static void Draw(Painter p, int district, float cameraX, float time)
        {
            if (district == 1) Containers(p, cameraX, time);
            else if (district == 2) Warehouses(p, cameraX, time);
            else Pier(p, cameraX, time);
        }

        // ───── 第一段：货柜码头（橙色钠灯、彩色货柜、吊机） ─────

        private static void Containers(Painter p, float cameraX, float time)
        {
            Sky(p, Rgb(0x1a2a3e), Rgb(0x070b16));
            var far = cameraX * 0.55f;
            for (var i = 0; i < 5; i++) Crane(p, far - 5f + i * 4.6f, Rgb(0x111c2e), time + i);

            var mid = cameraX * 0.2f;
            var colors = new[] { Rgb(0x5a3229), Rgb(0x1d4a54), Rgb(0x57481f), Rgb(0x2b3a5c), Rgb(0x3f2f45) };
            for (var column = 0; column < 10; column++)
            {
                var x = mid - 6f + column * 2.75f;
                var levels = 1 + (int)(Hash(column * 7 + 1) * 2.6f);
                for (var level = 0; level < levels; level++)
                    Container(p, x + (Hash(column * 13 + level) - 0.5f) * 0.3f, HorizonY + level * 0.98f,
                        colors[(column * 2 + level * 3) % colors.Length]);
            }

            Ground(p, Rgb(0x1c2533), Rgb(0x2a3548));
            for (var x = Left; x < Right; x += 1.7f) p.Rect(x, -3.62f, 0.85f, 0.07f, Rgb(0x8a6d28, 0.7f));
            p.Rect(Left, HorizonY - 0.12f, Right - Left, 0.12f, Rgb(0xb8902f, 0.55f));
            for (var i = 0; i < 6; i++)
            {
                var x = 0.8f + i * 3.9f;
                Puddle(p, new Vector2(x + 1.3f, -2.1f - Hash(i + 40) * 1.6f), 1.1f, Rgb(0xffa94d), time + i);
                Lamp(p, x, Rgb(0xffb257), time);
            }
        }

        private static void Container(Painter p, float x, float y, Color color)
        {
            p.Rect(x, y, 2.6f, 0.95f, color * 0.55f);
            p.Rect(x + 0.05f, y + 0.05f, 2.5f, 0.85f, color);
            for (var r = x + 0.2f; r < x + 2.45f; r += 0.19f) p.Rect(r, y + 0.1f, 0.06f, 0.75f, color * 0.72f);
            p.Rect(x + 0.05f, y + 0.86f, 2.5f, 0.05f, Color.Lerp(color, Color.white, 0.18f));
        }

        private static void Crane(Painter p, float x, Color color, float time)
        {
            p.Line(new Vector2(x, HorizonY), new Vector2(x + 0.45f, 3.1f), 0.12f, color);
            p.Line(new Vector2(x + 1.3f, HorizonY), new Vector2(x + 0.85f, 3.1f), 0.12f, color);
            for (var y = 0.3f; y < 3f; y += 0.55f)
                p.Line(new Vector2(x + 0.1f + y * 0.1f, y), new Vector2(x + 1.2f - y * 0.1f, y + 0.4f), 0.05f, color);
            p.Rect(x - 1.1f, 3.05f, 3.6f, 0.2f, color);
            p.Line(new Vector2(x + 0.65f, 3.9f), new Vector2(x - 1.05f, 3.2f), 0.04f, color);
            p.Line(new Vector2(x + 0.65f, 3.9f), new Vector2(x + 2.45f, 3.2f), 0.04f, color);
            p.Line(new Vector2(x + 0.65f, 3.2f), new Vector2(x + 0.65f, 3.9f), 0.1f, color);
            p.Line(new Vector2(x - 0.7f, 3.05f), new Vector2(x - 0.7f, 2.2f), 0.025f, color);
            var blink = Mathf.Repeat(time * 0.7f, 1f) < 0.5f ? 1f : 0.25f;
            p.Glow(new Vector2(x + 0.65f, 3.95f), 0.25f, 0.25f, Rgb(0xff4d4d, blink));
        }

        private static void Lamp(Painter p, float x, Color light, float time)
        {
            var flicker = 0.92f + 0.08f * Mathf.Sin(time * 13f + x * 5f);
            var head = new Vector2(x + 0.45f, 2.05f);
            p.Line(new Vector2(x, HorizonY), new Vector2(x, 2.2f), 0.09f, Rgb(0x0c121d));
            p.Line(new Vector2(x, 2.2f), head, 0.08f, Rgb(0x0c121d));
            var faded = new Color(light.r, light.g, light.b, 0f);
            var beam = new Color(light.r, light.g, light.b, 0.13f * flicker);
            p.Quad(head + new Vector2(-0.12f, 0), head + new Vector2(0.12f, 0), new Vector2(head.x + 1.3f, -1.6f),
                new Vector2(head.x - 1.3f, -1.6f), beam, beam, faded, faded);
            p.Glow(head, 0.55f, 0.45f, new Color(light.r, light.g, light.b, 0.6f * flicker));
            p.Rect(head.x - 0.16f, head.y - 0.05f, 0.32f, 0.1f, Color.Lerp(light, Color.white, 0.5f));
        }

        // ───── 第二段：旧仓库巷（砖墙、霓虹、鹅卵石） ─────

        private static void Warehouses(Painter p, float cameraX, float time)
        {
            Sky(p, Rgb(0x2a1b3a), Rgb(0x0b0714));
            var mid = cameraX * 0.18f;
            for (var block = 0; block < 8; block++)
            {
                var x = mid - 5f + block * 3.5f;
                var height = 3.3f + Hash(block + 5) * 1.4f;
                var wall = block % 2 == 0 ? Rgb(0x3a2430) : Rgb(0x2f2438);
                p.Gradient(x, HorizonY, 3.4f, height, wall, wall * 0.6f);
                for (var y = HorizonY + 0.16f; y < HorizonY + height; y += 0.2f) p.Rect(x, y, 3.4f, 0.022f, Rgb(0x120b14, 0.7f));
                for (var row = 0; row < 3; row++)
                for (var col = 0; col < 3; col++)
                {
                    var lit = Hash(block * 31 + row * 7 + col) > 0.74f;
                    var wx = x + 0.3f + col * 1.05f;
                    var wy = 0.95f + row * 0.95f;
                    if (wy + 0.6f > HorizonY + height) continue;
                    p.Rect(wx - 0.05f, wy - 0.07f, 0.72f, 0.66f, Rgb(0x130c17));
                    p.Rect(wx, wy, 0.62f, 0.52f, lit ? Rgb(0xd99a4a, 0.85f) : Rgb(0x1b2033));
                    p.Rect(wx + 0.29f, wy, 0.04f, 0.52f, Rgb(0x130c17));
                }
                p.Rect(x + 3.3f, HorizonY, 0.1f, height, Rgb(0x171019));
                if (block % 2 == 0) Door(p, x + 1.0f);
                else Awning(p, x + 0.6f);
            }
            for (var i = 0; i < 6; i++)
                Neon(p, new Vector2(mid - 2.6f + i * 4.1f, 1.95f + Hash(i + 90) * 0.5f), i, time);

            Ground(p, Rgb(0x1f1b2a), Rgb(0x2d2739));
            var row2 = 0;
            for (var y = -5f; y < HorizonY - 0.1f; y += 0.26f, row2++)
            for (var x = Left + (row2 % 2) * 0.24f; x < Right; x += 0.48f)
                p.Ellipse(new Vector2(x, y), 0.2f, 0.09f, Rgb(0x3a3348, 0.75f), Rgb(0x2a2536, 0.6f), 8);
            for (var i = 0; i < 7; i++)
                Puddle(p, new Vector2(1.2f + i * 3.1f, -1.7f - Hash(i + 60) * 2f), 0.95f,
                    i % 2 == 0 ? Rgb(0xff4fb0) : Rgb(0x4dffb0), time + i);
            for (var i = 0; i < 5; i++) Crate(p, 2.2f + i * 4.3f, HorizonY - 0.05f);
        }

        private static void Door(Painter p, float x)
        {
            p.Rect(x, HorizonY, 1.4f, 1.25f, Rgb(0x1a2226));
            for (var y = HorizonY + 0.1f; y < HorizonY + 1.2f; y += 0.14f) p.Rect(x + 0.05f, y, 1.3f, 0.04f, Rgb(0x32424a));
        }

        private static void Awning(Painter p, float x)
        {
            p.Rect(x + 0.1f, HorizonY, 2f, 1.0f, Rgb(0x170f16));
            for (var i = 0; i < 8; i++)
                p.Quad(new Vector2(x + i * 0.3f, 0.45f), new Vector2(x + 0.1f + i * 0.28f, 0.85f),
                    new Vector2(x + 0.38f + i * 0.28f, 0.85f), new Vector2(x + 0.3f + i * 0.3f, 0.45f),
                    i % 2 == 0 ? Rgb(0x6d2b3f) : Rgb(0x8d7a5a));
        }

        private static void Neon(Painter p, Vector2 at, int kind, float time)
        {
            var color = kind % 3 == 0 ? Rgb(0xff4fb0) : kind % 3 == 1 ? Rgb(0x4dffb0) : Rgb(0x57c8ff);
            var on = kind % 4 != 1 || Mathf.Repeat(time * 2.3f, 5f) > 0.35f;
            var alpha = on ? 1f : 0.2f;
            color.a = alpha;
            p.Glow(at, 1.0f, 0.75f, new Color(color.r, color.g, color.b, 0.28f * alpha));
            p.Rect(at.x - 0.62f, at.y - 0.36f, 1.24f, 0.72f, Rgb(0x0d0a14, 0.9f));
            void Stroke(float x0, float y0, float x1, float y1) =>
                p.Capsule(at + new Vector2(x0, y0), at + new Vector2(x1, y1), 0.028f, 0.028f, color);
            if (kind % 3 == 0) // 鱼
            {
                Stroke(-0.4f, 0, -0.12f, 0.2f); Stroke(-0.12f, 0.2f, 0.2f, 0); Stroke(0.2f, 0, -0.12f, -0.2f);
                Stroke(-0.12f, -0.2f, -0.4f, 0); Stroke(0.2f, 0, 0.44f, 0.18f); Stroke(0.44f, 0.18f, 0.44f, -0.18f);
                Stroke(0.44f, -0.18f, 0.2f, 0);
            }
            else if (kind % 3 == 1) // 锚
            {
                Stroke(0, 0.25f, 0, -0.24f); Stroke(-0.2f, 0.12f, 0.2f, 0.12f); Stroke(-0.34f, -0.06f, -0.18f, -0.22f);
                Stroke(-0.18f, -0.22f, 0, -0.25f); Stroke(0, -0.25f, 0.18f, -0.22f); Stroke(0.18f, -0.22f, 0.34f, -0.06f);
            }
            else // 雨滴
            {
                for (var i = -1; i <= 1; i++)
                {
                    Stroke(i * 0.32f + 0.1f, 0.2f, i * 0.32f - 0.08f, -0.14f);
                    p.Circle(at + new Vector2(i * 0.32f - 0.08f, -0.16f), 0.07f, color, 10);
                }
            }
        }

        private static void Crate(Painter p, float x, float y)
        {
            p.Rect(x, y, 0.8f, 0.62f, Rgb(0x4a3324));
            p.Rect(x + 0.06f, y + 0.06f, 0.68f, 0.5f, Rgb(0x6b4a30));
            p.Line(new Vector2(x + 0.08f, y + 0.08f), new Vector2(x + 0.72f, y + 0.54f), 0.07f, Rgb(0x4a3324));
            p.Rect(x + 0.5f, y + 0.62f, 0.55f, 0.38f, Rgb(0x3d2a1f));
        }

        // ───── 第三段：趸船尽头（开阔海面、灯塔、木板甲板） ─────

        private static void Pier(Painter p, float cameraX, float time)
        {
            Sky(p, Rgb(0x2c4a52), Rgb(0x071014));
            for (var i = 0; i < 14; i++)
                p.Glow(new Vector2(cameraX * 0.8f - 9f + i * 1.7f + Mathf.Sin(time * 0.1f + i) * 0.4f, 2.6f + Hash(i) * 1.6f),
                    1.8f, 0.55f, Rgb(0x0b161c, 0.75f));

            var far = cameraX * 0.7f;
            // 海面
            p.Gradient(Left, HorizonY, Right - Left, 1.75f, Rgb(0x0c2329), Rgb(0x1c3b44));
            for (var i = 0; i < 90; i++)
            {
                var x = Left + Hash(i * 3) * (Right - Left);
                var y = HorizonY + 0.1f + Hash(i * 3 + 1) * 1.55f;
                var glint = 0.15f + 0.25f * Mathf.Max(0, Mathf.Sin(time * 1.6f + i));
                p.Rect(x + Mathf.Sin(time * 0.6f + i) * 0.15f, y, 0.25f + Hash(i * 3 + 2) * 0.4f, 0.025f, Rgb(0x8fd0d0, glint));
            }
            Ship(p, far - 4.2f, 1.0f);
            Lighthouse(p, far + 3.6f, 1.2f, time);

            for (var x = Left; x < Right; x += 1.25f)
            {
                p.Rect(x, HorizonY, 0.09f, 0.85f, Rgb(0x0a1114));
                p.Line(new Vector2(x, 0.3f), new Vector2(x + 0.62f, 0.14f), 0.035f, Rgb(0x6e7f86));
                p.Line(new Vector2(x + 0.62f, 0.14f), new Vector2(x + 1.25f, 0.3f), 0.035f, Rgb(0x6e7f86));
            }

            Ground(p, Rgb(0x2b2621), Rgb(0x3a332b));
            var board = 0;
            for (var y = -5f; y < HorizonY - 0.05f; y += 0.34f, board++)
            {
                p.Rect(Left, y, Right - Left, 0.035f, Rgb(0x14110e));
                for (var x = Left + Hash(board) * 3f; x < Right; x += 3.1f)
                {
                    p.Rect(x, y, 0.035f, 0.34f, Rgb(0x14110e));
                    p.Circle(new Vector2(x + 0.14f, y + 0.17f), 0.026f, Rgb(0x8a8378, 0.7f), 6);
                }
            }
            p.Rect(Left, HorizonY - 0.1f, Right - Left, 0.14f, Rgb(0x171411));
            for (var i = 0; i < 6; i++)
            {
                Bollard(p, 1.4f + i * 3.6f);
                Puddle(p, new Vector2(2.8f + i * 3.5f, -1.8f - Hash(i + 80) * 1.9f), 0.85f, Rgb(0x8fe3ff), time + i);
            }
            var pulse = 0.55f + 0.45f * Mathf.Sin(time * 3.2f);
            for (var i = 0; i < 3; i++)
            {
                var at = new Vector2(3f + i * 7f, 0.62f);
                p.Line(new Vector2(at.x, HorizonY), at, 0.07f, Rgb(0x0a1114));
                p.Glow(at, 0.55f, 0.55f, Rgb(0xff3b30, 0.6f * pulse));
                p.Circle(at, 0.08f, Rgb(0xff6a5a));
            }
        }

        private static void Ship(Painter p, float x, float y)
        {
            var hull = Rgb(0x091218);
            p.Polygon(hull, new Vector2(x, y + 0.5f), new Vector2(x + 4.4f, y + 0.5f), new Vector2(x + 3.8f, y - 0.1f),
                new Vector2(x + 0.6f, y - 0.1f));
            p.Rect(x + 2.6f, y + 0.5f, 1.1f, 0.6f, hull);
            p.Rect(x + 3.0f, y + 1.1f, 0.35f, 0.4f, hull);
            p.Line(new Vector2(x + 1.0f, y + 0.5f), new Vector2(x + 1.0f, y + 1.7f), 0.07f, hull);
            for (var i = 0; i < 4; i++) p.Rect(x + 2.72f + i * 0.23f, y + 0.78f, 0.11f, 0.11f, Rgb(0xffd27a, 0.9f));
        }

        private static void Lighthouse(Painter p, float x, float y, float time)
        {
            var lamp = new Vector2(x, y + 2.05f);
            var angle = Mathf.Sin(time * 0.55f) * 0.5f;
            var direction = new Vector2(-Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f);
            var side = new Vector2(-direction.y, direction.x);
            var bright = Rgb(0xfff2bd, 0.28f);
            var faded = Rgb(0xfff2bd, 0f);
            p.Quad(lamp, lamp, lamp + direction * 7f + side * 0.9f, lamp + direction * 7f - side * 0.9f, bright, bright, faded, faded);
            p.Glow(new Vector2(x, y - 0.1f), 1.2f, 0.25f, Rgb(0x05090c, 0.9f));
            p.Polygon(Rgb(0x9aa7ab), new Vector2(x - 0.34f, y - 0.1f), new Vector2(x - 0.2f, y + 1.85f),
                new Vector2(x + 0.2f, y + 1.85f), new Vector2(x + 0.34f, y - 0.1f));
            p.Rect(x - 0.3f, y + 0.4f, 0.6f, 0.3f, Rgb(0x8c3b35));
            p.Rect(x - 0.25f, y + 1.15f, 0.5f, 0.3f, Rgb(0x8c3b35));
            p.Rect(x - 0.3f, y + 1.85f, 0.6f, 0.08f, Rgb(0x11181c));
            p.Glow(lamp, 0.6f, 0.6f, Rgb(0xfff2bd, 0.8f));
            p.Rect(x - 0.14f, y + 1.93f, 0.28f, 0.24f, Rgb(0xfff6d0));
            p.Polygon(Rgb(0x11181c), new Vector2(x - 0.24f, y + 2.17f), new Vector2(x, y + 2.45f), new Vector2(x + 0.24f, y + 2.17f));
        }

        private static void Bollard(Painter p, float x)
        {
            var at = new Vector2(x, HorizonY - 0.08f);
            p.Capsule(at, at + new Vector2(0, 0.34f), 0.17f, 0.13f, Rgb(0x141a1f));
            p.Rect(x - 0.22f, at.y + 0.34f, 0.44f, 0.1f, Rgb(0x39464d));
            for (var r = 0; r < 3; r++)
                p.Ellipse(new Vector2(x + 0.45f, at.y - 0.05f + r * 0.05f), 0.3f - r * 0.04f, 0.09f, Rgb(0x8a7a55), Rgb(0x55492f), 14);
        }

        // ───── 通用部件 ─────

        private static void Sky(Painter p, Color low, Color high) => p.Gradient(Left - 4f, HorizonY, Right - Left + 8f, Top - HorizonY, low, high);

        private static void Ground(Painter p, Color near, Color far)
        {
            p.Gradient(Left - 4f, Bottom, Right - Left + 8f, HorizonY - Bottom, near * 0.8f + new Color(0, 0, 0, 0.2f), far);
        }

        private static void Puddle(Painter p, Vector2 at, float size, Color reflection, float time)
        {
            p.Ellipse(at, size, size * 0.17f, Rgb(0x0a1220, 0.55f), Rgb(0x0a1220, 0.3f), 20);
            for (var i = 0; i < 4; i++)
            {
                var wobble = Mathf.Sin(time * 2.1f + i * 1.7f) * 0.12f;
                var half = size * (0.55f - i * 0.09f);
                p.Rect(at.x - half + wobble, at.y - 0.08f + i * 0.045f, half * 2f, 0.018f,
                    new Color(reflection.r, reflection.g, reflection.b, 0.3f));
            }
        }

        public static void Rain(Painter p, float cameraX, float time, int district)
        {
            var color = district == 2 ? Rgb(0xc9b8ff, 0.3f) : Rgb(0xaed4ff, 0.3f);
            var faded = new Color(color.r, color.g, color.b, 0.04f);
            for (var i = 0; i < 230; i++)
            {
                var speed = 11f + Hash(i * 5 + 1) * 5f;
                var y = 4.6f - Mathf.Repeat(Hash(i * 5 + 2) * 10f + time * speed, 9.4f);
                var x = cameraX - 9f + Mathf.Repeat(Hash(i * 5 + 3) * 18f - time * 2.2f, 18f);
                var length = 0.22f + Hash(i * 5 + 4) * 0.3f;
                p.Line(new Vector2(x, y), new Vector2(x + length * 0.2f, y + length), 0.014f, color, faded);
            }
            for (var i = 0; i < 45; i++)
            {
                var cycle = time * 2.6f + Hash(i + 200) * 7f;
                var age = cycle - Mathf.Floor(cycle);
                var seed = i * 101 + (int)Mathf.Floor(cycle);
                var at = new Vector2(cameraX - 8f + Hash(seed) * 16f, -4.1f + Hash(seed + 7) * 3.5f);
                var spread = 0.04f + age * 0.12f;
                var fade = Rgb(0xcfe8ff, 0.35f * (1f - age));
                p.Line(at + new Vector2(-spread, 0), at + new Vector2(-spread * 0.3f, spread * 0.6f), 0.012f, fade);
                p.Line(at + new Vector2(spread, 0), at + new Vector2(spread * 0.3f, spread * 0.6f), 0.012f, fade);
            }
            if (district == 3)
            {
                var strike = Mathf.Repeat(time, 9.5f);
                if (strike < 0.08f || (strike > 0.16f && strike < 0.22f))
                    p.Rect(cameraX - 12f, -6f, 24f, 12f, Rgb(0xcfe6ff, 0.12f));
            }
        }
    }
}
