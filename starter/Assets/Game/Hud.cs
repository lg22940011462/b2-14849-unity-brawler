using System;
using System.Collections.Generic;
using AlleyDock.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static AlleyDock.Game.Stage;

namespace AlleyDock.Game
{
    /// <summary>用代码搭的界面：标题、战斗信息、暂停、结算和伤害数字。设计分辨率 1280×720。</summary>
    public sealed class Hud
    {
        public const string KeyHelp = "移动 WASD / 方向键　　轻拳 J　　重踢 K　　闪避 L　　抓投 I　　暂停 Esc　　重开 R（暂停与结算时）";

        private static readonly string[] DistrictNames = { "货柜码头", "旧仓库巷", "趸船尽头" };

        private readonly Font _font;
        private readonly RectTransform _root, _numbersLayer;
        private readonly GameObject _battle, _title, _pause, _result, _bossPanel;
        private readonly Image _playerFill, _playerLag, _bossFill, _bossLag;
        private readonly Text _playerHp, _district, _time, _enemies, _bossHp, _hint, _resultTitle, _resultInfo;
        private readonly List<Text> _numbers = new List<Text>();
        private float _playerShown = 1f, _bossShown = 1f;

        public Hud(Transform parent, Font font, Action start, Action resume, Action restart, Action toTitle)
        {
            _font = font;
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(parent, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root = (RectTransform)canvasObject.transform;

            if (EventSystem.current == null)
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                events.transform.SetParent(parent, false);
                // 键盘由 GameRoot 统一处理，避免回车或空格再“点”一次按钮
                events.GetComponent<EventSystem>().sendNavigationEvents = false;
            }

            _numbersLayer = Panel("Numbers", _root, null);
            Stretch(_numbersLayer);

            // ── 战斗信息 ──
            _battle = Layer("Battle");
            var battle = (RectTransform)_battle.transform;

            var playerPanel = Panel("Player", battle, Rgb(0x070b14, .78f));
            Place(playerPanel, new Vector2(0, 1), new Vector2(16, -14), new Vector2(360, 72));
            Label(playerPanel, "PlayerName", "生命", 22, Rgb(0x8ff0f8), new Vector2(0, 1), new Vector2(14, -6), new Vector2(120, 30), TextAnchor.MiddleLeft);
            _playerHp = Label(playerPanel, "PlayerHp", "", 22, Color.white, new Vector2(1, 1), new Vector2(-14, -6), new Vector2(180, 30), TextAnchor.MiddleRight);
            (_playerLag, _playerFill) = Bar(playerPanel, new Vector2(14, -44), new Vector2(332, 16), Rgb(0x4fe3f0));

            var centre = Panel("Centre", battle, Rgb(0x070b14, .72f));
            Place(centre, new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(330, 72));
            _district = Label(centre, "District", "", 24, Color.white, new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(320, 34), TextAnchor.MiddleCenter);
            _time = Label(centre, "Time", "", 18, Rgb(0xaebbd0), new Vector2(.5f, 1), new Vector2(0, -42), new Vector2(320, 24), TextAnchor.MiddleCenter);

            var right = Panel("Right", battle, Rgb(0x070b14, .72f));
            Place(right, new Vector2(1, 1), new Vector2(-16, -14), new Vector2(180, 38));
            _enemies = Label(right, "Enemies", "", 20, Color.white, new Vector2(.5f, .5f), Vector2.zero, new Vector2(170, 34), TextAnchor.MiddleCenter);

            var boss = Panel("Boss", battle, Rgb(0x14070a, .82f));
            Place(boss, new Vector2(1, 1), new Vector2(-16, -58), new Vector2(360, 66));
            _bossPanel = boss.gameObject;
            Label(boss, "BossName", "头目", 22, Rgb(0xff8a7d), new Vector2(0, 1), new Vector2(14, -4), new Vector2(120, 30), TextAnchor.MiddleLeft);
            _bossHp = Label(boss, "BossHp", "", 20, Color.white, new Vector2(1, 1), new Vector2(-14, -4), new Vector2(200, 30), TextAnchor.MiddleRight);
            (_bossLag, _bossFill) = Bar(boss, new Vector2(14, -42), new Vector2(332, 14), Rgb(0xff5a4d));
            var half = Panel("Half", boss, Rgb(0xffe08a));
            Place(half, new Vector2(0, 1), new Vector2(14 + 166 - 1, -39), new Vector2(2, 20));

            _hint = Label(battle, "Hint", "", 28, Color.white, new Vector2(.5f, 1), new Vector2(0, -132), new Vector2(900, 44), TextAnchor.MiddleCenter);

            var keys = Panel("Keys", battle, Rgb(0x04070e, .82f));
            keys.anchorMin = new Vector2(0, 0);
            keys.anchorMax = new Vector2(1, 0);
            keys.pivot = new Vector2(.5f, 0);
            keys.anchoredPosition = Vector2.zero;
            keys.sizeDelta = new Vector2(0, 34);
            Label(keys, "KeyHelp", KeyHelp, 17, Rgb(0xd5ddea), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1240, 30), TextAnchor.MiddleCenter);

            // ── 标题 ──
            _title = Layer("Title");
            var title = (RectTransform)_title.transform;
            Stretch(Panel("Shade", title, Rgb(0x03060d, .12f)));
            var titlePanel = Panel("TitlePanel", title, Rgb(0x060a14, .9f));
            Place(titlePanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(740, 500));
            Stripe(titlePanel, new Vector2(.5f, 1), new Vector2(740, 6));
            Label(titlePanel, "Name", "雨巷码头", 96, Rgb(0xf2f6ff), new Vector2(.5f, 1), new Vector2(0, -30), new Vector2(720, 130), TextAnchor.MiddleCenter);
            Label(titlePanel, "Sub", "雨夜清场：闯过三段街区，放倒会换招的头目", 24, Rgb(0x8ff0f8), new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(720, 36), TextAnchor.MiddleCenter);
            Button(titlePanel, "StartButton", "开始游戏（回车）", new Vector2(.5f, 1), new Vector2(0, -236), new Vector2(320, 64), start);
            Label(titlePanel, "Keys",
                "移动　WASD / 方向键\n轻拳 J　　重踢 K　　闪避 L　　抓投 I\n暂停 Esc　　重开 R（暂停与结算时）\n轻拳打中后再按轻拳或重踢可以连段",
                21, Rgb(0xd5ddea), new Vector2(.5f, 1), new Vector2(0, -326), new Vector2(720, 150), TextAnchor.UpperCenter);

            // ── 暂停 ──
            _pause = Layer("Pause");
            var pause = (RectTransform)_pause.transform;
            Stretch(Panel("Shade", pause, Rgb(0x02040a, .62f)));
            var pausePanel = Panel("PausePanel", pause, Rgb(0x0a101e, .96f));
            Place(pausePanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(440, 390));
            Stripe(pausePanel, new Vector2(.5f, 1), new Vector2(440, 6));
            Label(pausePanel, "Name", "暂停", 56, Color.white, new Vector2(.5f, 1), new Vector2(0, -26), new Vector2(420, 76), TextAnchor.MiddleCenter);
            Button(pausePanel, "ResumeButton", "继续（Esc）", new Vector2(.5f, 1), new Vector2(0, -126), new Vector2(300, 62), resume);
            Button(pausePanel, "RestartButton", "重开（R）", new Vector2(.5f, 1), new Vector2(0, -206), new Vector2(300, 62), restart);
            Button(pausePanel, "TitleButton", "回到标题", new Vector2(.5f, 1), new Vector2(0, -286), new Vector2(300, 62), toTitle);

            // ── 结算 ──
            _result = Layer("Result");
            var result = (RectTransform)_result.transform;
            Stretch(Panel("Shade", result, Rgb(0x02040a, .55f)));
            var resultPanel = Panel("ResultPanel", result, Rgb(0x0a101e, .95f));
            Place(resultPanel, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 430));
            Stripe(resultPanel, new Vector2(.5f, 1), new Vector2(600, 6));
            _resultTitle = Label(resultPanel, "Outcome", "", 80, Color.white, new Vector2(.5f, 1), new Vector2(0, -24), new Vector2(560, 110), TextAnchor.MiddleCenter);
            _resultInfo = Label(resultPanel, "Info", "", 28, Rgb(0xd5ddea), new Vector2(.5f, 1), new Vector2(0, -150), new Vector2(560, 130), TextAnchor.MiddleCenter);
            Button(resultPanel, "RestartButton", "重开（R）", new Vector2(.5f, 1), new Vector2(-135, -310), new Vector2(240, 66), restart);
            Button(resultPanel, "TitleButton", "回到标题", new Vector2(.5f, 1), new Vector2(135, -310), new Vector2(240, 66), toTitle);
        }

        public void Refresh(string screen, Simulation simulation, WorldView world, float time, float deltaTime)
        {
            _title.SetActive(screen == "Title");
            _battle.SetActive(screen != "Title");
            _pause.SetActive(screen == "Paused");
            _result.SetActive(screen == "Result");
            _numbersLayer.gameObject.SetActive(screen != "Title");
            if (screen == "Title")
            {
                _playerShown = _bossShown = 1f;
                return;
            }

            var fighters = simulation.Fighters;
            var player = fighters[0];
            _playerHp.text = $"{player.Hp} / {player.MaxHp}";
            SetBar(_playerFill, _playerLag, player.Hp / (float)player.MaxHp, ref _playerShown, deltaTime);
            _district.text = $"第 {simulation.District} 街区 · {DistrictNames[simulation.District - 1]}";
            _time.text = "用时 " + FormatTime(simulation.StepCount);

            var alive = 0;
            var boss = default(FighterView);
            var hasBoss = false;
            for (var i = 1; i < fighters.Count; i++)
            {
                if (fighters[i].State != FighterState.Dead) alive++;
                if (fighters[i].Kind != FighterKind.Boss) continue;
                boss = fighters[i];
                hasBoss = true;
            }
            _enemies.text = $"剩余敌人 {alive}";
            _bossPanel.SetActive(hasBoss);
            if (hasBoss)
            {
                _bossHp.text = $"{boss.Hp} / {boss.MaxHp}";
                SetBar(_bossFill, _bossLag, boss.Hp / (float)boss.MaxHp, ref _bossShown, deltaTime);
            }
            else _bossShown = 1f;

            _hint.color = Color.white;
            if (hasBoss && boss.Move == Move.Charge && boss.State == FighterState.Startup)
            {
                _hint.text = "头目蓄力冲撞！换个纵深躲开红色区域";
                _hint.color = Mathf.Repeat(time * 5f, 1f) < .5f ? Rgb(0xff6a55) : Rgb(0xffe08a);
            }
            else if (simulation.Phase == Phase.Playing && alive == 0 && simulation.District < 3)
            {
                _hint.text = "街区清空！向右走到尽头  →";
                _hint.color = Rgb(0x8dffcb);
            }
            else _hint.text = "";

            if (screen == "Result")
            {
                var won = simulation.Phase == Phase.Victory;
                _resultTitle.text = won ? "胜利" : "失败";
                _resultTitle.color = won ? Rgb(0x8dffcb) : Rgb(0xff7a6b);
                _resultInfo.text = $"总用时　{FormatTime(simulation.StepCount)}\n剩余生命　{player.Hp}\n" +
                                   (won ? "码头安静了。" : $"倒在第 {simulation.District} 街区。");
            }

            DrawNumbers(world, time);
        }

        private static string FormatTime(int steps)
        {
            var tenths = steps * 10 / 60;
            return $"{tenths / 600}:{tenths / 10 % 60:00}.{tenths % 10}";
        }

        private void DrawNumbers(WorldView world, float time)
        {
            var used = 0;
            var size = _root.rect.size;
            foreach (var number in world.Numbers)
            {
                if (used == _numbers.Count)
                    _numbers.Add(Label(_numbersLayer, "Damage", "", 30, Color.white, Vector2.zero, Vector2.zero, new Vector2(110, 48), TextAnchor.MiddleCenter));
                var label = _numbers[used++];
                var age = (time - number.Born) / WorldView.NumberLife;
                var viewport = world.ToViewport(number.Position + new Vector2(0, age * .7f));
                label.gameObject.SetActive(true);
                var rect = label.rectTransform;
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchoredPosition = new Vector2(viewport.x * size.x, viewport.y * size.y);
                label.text = number.Amount.ToString();
                label.fontSize = number.Amount >= 10 ? 40 : 30;
                var color = number.OnPlayer ? Rgb(0xff6a55) : number.Amount >= 10 ? Rgb(0xffd23a) : Color.white;
                color.a = Mathf.Clamp01(2f - age * 2f);
                label.color = color;
            }
            for (var i = used; i < _numbers.Count; i++) _numbers[i].gameObject.SetActive(false);
        }

        private static void SetBar(Image fill, Image lag, float value, ref float shown, float deltaTime)
        {
            shown = value > shown ? value : Mathf.MoveTowards(shown, value, deltaTime * .5f);
            SetFill(fill, value);
            SetFill(lag, shown);
        }

        private static void SetFill(Image image, float value) =>
            image.rectTransform.sizeDelta = new Vector2(image.rectTransform.parent.GetComponent<RectTransform>().sizeDelta.x * Mathf.Clamp01(value), 0);

        private (Image lag, Image fill) Bar(RectTransform parent, Vector2 position, Vector2 size, Color color)
        {
            var back = Panel("Bar", parent, Rgb(0x2a1f2c));
            Place(back, new Vector2(0, 1), position, size);
            Image Fill(string name, Color tint)
            {
                var rect = Panel(name, back, tint);
                rect.anchorMin = new Vector2(0, 0);
                rect.anchorMax = new Vector2(0, 1);
                rect.pivot = new Vector2(0, .5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(size.x, 0);
                return rect.GetComponent<Image>();
            }
            return (Fill("Lag", Rgb(0xfff0c0, .85f)), Fill("Fill", color));
        }

        private GameObject Layer(string name)
        {
            var rect = Panel(name, _root, null);
            Stretch(rect);
            return rect.gameObject;
        }

        private static RectTransform Panel(string name, RectTransform parent, Color? color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            if (color.HasValue)
            {
                var image = go.AddComponent<Image>();
                image.color = color.Value;
                image.raycastTarget = false;
            }
            return rect;
        }

        private static void Stripe(RectTransform parent, Vector2 anchor, Vector2 size) =>
            Place(Panel("Stripe", parent, Rgb(0x4fe3f0)), anchor, Vector2.zero, size);

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>锚点与轴心取同一个值，位置是相对锚点的偏移。</summary>
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private Text Label(RectTransform parent, string name, string content, int size, Color color, Vector2 anchor,
            Vector2 position, Vector2 box, TextAnchor alignment)
        {
            var rect = Panel(name, parent, null);
            Place(rect, anchor, position, box);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        private void Button(RectTransform parent, string name, string content, Vector2 anchor, Vector2 position, Vector2 size, Action click)
        {
            var rect = Panel(name, parent, Color.white);
            Place(rect, anchor, position, size);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.normalColor = Rgb(0x1f6f7c);
            colors.highlightedColor = colors.selectedColor = Rgb(0x2b94a5);
            colors.pressedColor = Rgb(0x14505a);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
            button.onClick.AddListener(() => click());
            Label(rect, "Text", content, 28, Color.white, new Vector2(.5f, .5f), Vector2.zero, size, TextAnchor.MiddleCenter);
        }
    }
}
