using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>Everything written on the screen: score, bars, title, end card and the settings card.</summary>
    public sealed class Hud
    {
        private static readonly Color Gold = new Color(1f, 0.80f, 0.36f), Pale = new Color(0.92f, 0.95f, 0.98f), Steel = new Color(0.62f, 0.76f, 0.94f);
        private static readonly Color Card = new Color(0.035f, 0.05f, 0.075f, 0.86f), Dark = new Color(0.03f, 0.045f, 0.065f, 0.72f);
        private static readonly Color Lilac = new Color(0.70f, 0.80f, 0.90f);

        private readonly Font _font;
        private readonly Sprite _round, _boltIcon, _cloudIcon, _arrowIcon, _tickIcon;
        private readonly RectTransform _safe;
        private readonly Text _score, _pop, _readout;
        private readonly RectTransform _titleCard, _endCard, _pauseCard, _settingsCard;
        private readonly Text _titleTap, _endTitle, _endScore, _endWords, _endBest, _endTap, _week, _endSwitchWords;
        private readonly GameObject _charge, _danger;
        private readonly RectTransform _extraFill, _soClose, _soCloseFill, _soCloseMark;
        private readonly Text _worth;
        private int _worthShown;
        private readonly RectTransform _chargeFill, _chargeIcon, _dangerFill;
        private readonly Image _chargeColor;
        private readonly RectTransform _titleSettings, _endSettings, _pauseSettings, _titleSwitch, _endSwitch;
        private readonly List<Row> _rows = new List<Row>();
        private readonly RectTransform _titleStash, _endHome, _pauseHome, _lessonButton, _stashCard, _pauseButton, _skipButton, _hint, _arrow, _banner;
        private readonly Text _hintWords, _hintWhy, _bannerWords, _count, _stashSay, _stashCount;
        private readonly GoalRow[] _titleGoals, _endGoals, _pauseGoals;
        private readonly Swatch[,] _swatches = new Swatch[Looks.Kinds, Looks.Each];
        private Vector2 _arrowWay;
        private float _bannerLeft;
        private bool _hinting, _lesson;
        private int _reached;
        private Rect _lastSafeArea;
        private int _shownScore = -1;
        private RectTransform _card;     // the card on show, or null while running
        private float _closedAt = -10f;
        private float _popLeft, _popFor, _popFits = 2f, _time, _amount;

        /// <summary>Called when the player changes a setting.</summary>
        public Action Changed;

        /// <summary>Called when the player taps the button for the other kind of run.</summary>
        public Action Switched;

        /// <summary>Called for the pause button, for Home, for skipping the lesson and for playing it again.</summary>
        public Action Paused, GoneHome, Skipped, Lessoned;

        /// <summary>Called when a new look is chosen, or the stash is opened or closed. The number is the kind of look in hand, or -1.</summary>
        public Action<int> Dressed;

        /// <summary>One goal: words, how far along it is, and a bar behind them.</summary>
        private struct GoalRow
        {
            public Text Words, Tally;
            public RectTransform Fill;
            public Image Tick;
        }

        private struct Swatch
        {
            public RectTransform Area;
            public Image Ring, Main, Second;
            public Text Lock;
        }

        private struct Row
        {
            public RectTransform Area;
            public Text State;
            public Image Back;
            public Func<bool> Get;
            public Action<bool> Set;
        }

        /// <summary>Colours the top and bottom of letters differently.</summary>
        private sealed class TwoTone : BaseMeshEffect
        {
            public Color Top = Color.white, Bottom = Color.white;

            public override void ModifyMesh(VertexHelper helper)
            {
                var v = new UIVertex();
                for (int i = 0; i < helper.currentVertCount; i++)
                {
                    helper.PopulateUIVertex(ref v, i);
                    // Each letter has four corners; the first two are the upper ones.
                    Color c = i % 4 < 2 ? Top : Bottom;
                    c.a *= v.color.a / 255f;
                    v.color = c;
                    helper.SetUIVertex(v, i);
                }
            }
        }

        public Hud(Transform root)
        {
            var go = new GameObject("Hud");
            go.transform.SetParent(root, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000f, 1600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            _font = Resources.Load<Font>("RunnerRound");
            _round = Drawn(64, 30, p => { Vector2 q = new Vector2(Mathf.Max(Mathf.Abs(p.x) - 0.06f, 0f), Mathf.Max(Mathf.Abs(p.y) - 0.06f, 0f)); return q.magnitude < 0.92f; });
            _boltIcon = Drawn(64, 0, p => Inside(p, 0.0f, 0.95f, 0.5f, 0.95f, 0.2f, 0.05f, -0.4f, 0.05f) || Inside(p, -0.1f, 0.25f, 0.5f, 0.25f, -0.3f, -0.95f));
            _cloudIcon = Drawn(64, 0, p => (p - new Vector2(0f, 0.12f)).magnitude < 0.52f || (p - new Vector2(-0.52f, -0.16f)).magnitude < 0.38f
                || (p - new Vector2(0.52f, -0.14f)).magnitude < 0.4f || (Mathf.Abs(p.x) < 0.55f && p.y < 0f && p.y > -0.53f));

            _arrowIcon = Drawn(128, 0, p => Inside(p, 0f, 0.92f, 0.72f, 0.12f, -0.72f, 0.12f) || Mathf.Abs(p.x) < 0.27f && p.y < 0.14f && p.y > -0.85f);
            _tickIcon = Drawn(64, 0, p => Inside(p, -0.85f, 0.05f, -0.60f, 0.30f, -0.12f, -0.18f, -0.22f, -0.62f) || Inside(p, -0.38f, -0.44f, 0.62f, 0.72f, 0.88f, 0.48f, -0.16f, -0.68f));

            _safe = Rect(go.transform, "Safe area", Vector2.zero, Vector2.one);
            _score = Label(_safe, 118, 0f, 0.885f, 1f, 1f);
            Tone(_score, Color.white, Steel);

            _chargeFill = Bar(_boltIcon, new Color(0.62f, 0.86f, 1f), 0.858f, out _charge, out _chargeIcon);
            _chargeColor = _chargeFill.GetComponent<Image>();
            // Charge held past full is drawn over the full bar, in gold.
            _extraFill = Filling(_chargeFill.parent, Gold);
            _extraFill.gameObject.SetActive(false);
            _worth = Label(_safe, 60, 0.81f, 0.845f, 0.98f, 0.895f);
            Tone(_worth, Color.white, Gold);
            RectTransform cloudIcon;
            _dangerFill = Bar(_cloudIcon, new Color(1f, 0.52f, 0.62f), 0.822f, out _danger, out cloudIcon);
            _danger.SetActive(false);

            _pop = Label(_safe, 78, 0f, 0.735f, 1f, 0.81f);
            Tone(_pop, Color.white, Gold);

            // Title: big name on top, short help at the bottom, the scene in between.
            _titleCard = Rect(_safe, "Title", Vector2.zero, Vector2.one);
            Text name = Label(_titleCard, 178, 0f, 0.82f, 1f, 0.96f);
            name.text = "";
            Tone(name, new Color(0.97f, 0.99f, 1f), new Color(0.42f, 0.62f, 0.86f));
            Heavy(name, 4f);
            Name = name;
            Text line = Label(_titleCard, 46, 0.05f, 0.775f, 0.95f, 0.825f);
            line.text = "You stole its lightning. Run!";
            line.color = Pale;
            Heavy(line, 3f);
            Panel(_titleCard, 0.05f, 0.112f, 0.95f, 0.332f, Card);
            Text course = Label(_titleCard, 56, 0.06f, 0.285f, 0.94f, 0.328f);
            course.text = "This week's course";
            Tone(course, Color.white, Steel);
            _week = Label(_titleCard, 43, 0.06f, 0.25f, 0.94f, 0.286f);
            _week.color = Gold;
            _titleGoals = GoalRows(_titleCard, 0.075f, 0.925f, 0.206f, 0.0415f);
            _titleTap = Label(_titleCard, 74, 0f, 0.336f, 1f, 0.4f);
            _titleTap.text = "Tap to run";
            Tone(_titleTap, Color.white, Steel);
            Text words;
            _titleSwitch = Button(_titleCard, "Practice", 0.05f, 0.04f, 0.34f, 0.098f, out words);
            _titleStash = Button(_titleCard, "Stash", 0.355f, 0.04f, 0.645f, 0.098f, out words);
            _titleSettings = Button(_titleCard, "Settings", 0.66f, 0.04f, 0.95f, 0.098f, out words);

            _endCard = Rect(_safe, "End", Vector2.zero, Vector2.one);
            Panel(_endCard, 0.05f, 0.045f, 0.95f, 0.475f, Card);
            _endTitle = Label(_endCard, 46, 0.08f, 0.405f, 0.92f, 0.465f);
            _endTitle.color = Lilac;
            _endScore = Label(_endCard, 128, 0.06f, 0.315f, 0.94f, 0.41f);
            Tone(_endScore, Color.white, Gold);
            _endBest = Label(_endCard, 48, 0.08f, 0.27f, 0.92f, 0.318f);
            // How far this run came towards the best one, with a mark at the best.
            _soClose = Rect(_endCard, "So close", new Vector2(0.14f, 0.247f), new Vector2(0.86f, 0.265f));
            Panel(_soClose, 0f, 0f, 1f, 1f, new Color(1f, 1f, 1f, 0.13f));
            _soCloseFill = Filling(_soClose, Steel);
            _soCloseMark = Panel(_soClose, 0f, -0.35f, 0f, 1.35f, Gold).rectTransform;
            _endWords = Label(_endCard, 44, 0.08f, 0.182f, 0.92f, 0.242f);
            _endWords.color = Pale;
            _endTap = Label(_endCard, 64, 0.08f, 0.115f, 0.92f, 0.182f);
            _endTap.text = "Tap to run again";
            Tone(_endTap, Color.white, Steel);
            _endSwitch = Button(_endCard, "Practice", 0.08f, 0.058f, 0.385f, 0.108f, out _endSwitchWords);
            _endHome = Button(_endCard, "Home", 0.40f, 0.058f, 0.63f, 0.108f, out words);
            _endSettings = Button(_endCard, "Settings", 0.645f, 0.058f, 0.92f, 0.108f, out words);
            Panel(_endCard, 0.05f, 0.862f, 0.95f, 0.998f, Card);
            _endGoals = GoalRows(_endCard, 0.075f, 0.925f, 0.952f, 0.0415f);

            _pauseCard = Rect(_safe, "Pause", Vector2.zero, Vector2.one);
            Panel(_pauseCard, 0.06f, 0.33f, 0.94f, 0.68f, Card);
            Text paused = Label(_pauseCard, 112, 0.1f, 0.58f, 0.9f, 0.67f);
            paused.text = "Paused";
            Tone(paused, Color.white, Steel);
            Label(_pauseCard, 56, 0.1f, 0.535f, 0.9f, 0.585f).text = "Tap to carry on";
            _pauseGoals = GoalRows(_pauseCard, 0.09f, 0.91f, 0.488f, 0.0415f);
            _pauseHome = Button(_pauseCard, "Home", 0.09f, 0.342f, 0.49f, 0.394f, out words);
            _pauseSettings = Button(_pauseCard, "Settings", 0.51f, 0.342f, 0.91f, 0.394f, out words);

            _settingsCard = Rect(_safe, "Settings", Vector2.zero, Vector2.one);
            Panel(_settingsCard, 0.05f, 0.24f, 0.95f, 0.76f, new Color(0.045f, 0.06f, 0.09f, 0.97f));
            Text heading = Label(_settingsCard, 84, 0.1f, 0.675f, 0.9f, 0.75f);
            heading.text = "Settings";
            Tone(heading, Color.white, Steel);
            Choice("Music", 0.605f, () => Choices.Music, v => Choices.Music = v);
            Choice("Sounds", 0.535f, () => Choices.Sound, v => Choices.Sound = v);
            Choice("Vibration", 0.465f, () => Choices.Vibration, v => Choices.Vibration = v);
            Choice("Reduced motion", 0.395f, () => Choices.Calm, v => Choices.Calm = v);
            _lessonButton = Button(_settingsCard, "Play lesson", 0.09f, 0.27f, 0.49f, 0.335f, out words);
            Button(_settingsCard, "Close", 0.51f, 0.27f, 0.91f, 0.335f, out words);

            // The stash: three rows of looks, low enough to leave the thief in view.
            _stashCard = Rect(_safe, "Stash", Vector2.zero, Vector2.one);
            Panel(_stashCard, 0.05f, 0.03f, 0.95f, 0.342f, new Color(0.045f, 0.06f, 0.09f, 0.95f));
            Text stash = Label(_stashCard, 60, 0.09f, 0.288f, 0.45f, 0.336f);
            stash.text = "Stash";
            stash.alignment = TextAnchor.MiddleLeft;
            Tone(stash, Color.white, Steel);
            _stashCount = Label(_stashCard, 42, 0.42f, 0.288f, 0.91f, 0.336f);
            _stashCount.alignment = TextAnchor.MiddleRight;
            _stashCount.color = Gold;
            for (int kind = 0; kind < Looks.Kinds; kind++)
            {
                float bottom = 0.230f - kind * 0.056f;
                Text title = Label(_stashCard, 44, 0.09f, bottom, 0.30f, bottom + 0.05f);
                title.text = Looks.KindNames[kind];
                title.alignment = TextAnchor.MiddleLeft;
                for (int i = 0; i < Looks.Each; i++) _swatches[kind, i] = MakeSwatch(kind, i, 0.305f + i * 0.123f, bottom);
            }
            _stashSay = Label(_stashCard, 42, 0.08f, 0.082f, 0.92f, 0.116f);
            _stashSay.color = Pale;
            Button(_stashCard, "Close", 0.3f, 0.038f, 0.7f, 0.08f, out words);

            // While running: pause, the lesson's advice, and word of a goal that was reached.
            _pauseButton = Panel(_safe, 0.025f, 0.925f, 0.14f, 0.99f, new Color(0.06f, 0.09f, 0.13f, 0.55f)).rectTransform;
            Panel(_pauseButton, 0.30f, 0.24f, 0.44f, 0.76f, Pale).pixelsPerUnitMultiplier = 5f;
            Panel(_pauseButton, 0.56f, 0.24f, 0.70f, 0.76f, Pale).pixelsPerUnitMultiplier = 5f;
            _skipButton = Button(_safe, "Skip", 0.80f, 0.930f, 0.97f, 0.980f, out words);

            _hint = Rect(_safe, "Hint", Vector2.zero, Vector2.one);
            Panel(_hint, 0.06f, 0.665f, 0.94f, 0.79f, Card);
            _hintWords = Label(_hint, 90, 0.08f, 0.719f, 0.92f, 0.788f);
            Tone(_hintWords, Color.white, Gold);
            _hintWhy = Label(_hint, 44, 0.08f, 0.672f, 0.92f, 0.722f);
            _hintWhy.color = Pale;
            _arrow = Rect(_hint, "Arrow", new Vector2(0.5f, 0.23f), new Vector2(0.5f, 0.23f));
            _arrow.sizeDelta = new Vector2(190f, 190f);
            var arrow = _arrow.gameObject.AddComponent<Image>();
            arrow.sprite = _arrowIcon;
            arrow.raycastTarget = false;
            var rim = _arrow.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(0.02f, 0.035f, 0.06f, 0.9f);
            rim.effectDistance = new Vector2(5f, 5f);

            _banner = Rect(_safe, "Banner", new Vector2(0.09f, 0.665f), new Vector2(0.91f, 0.725f));
            Panel(_banner, 0f, 0f, 1f, 1f, new Color(0.10f, 0.30f, 0.26f, 0.92f));
            Image tick = Rect(_banner, "Tick", new Vector2(0.02f, 0.14f), new Vector2(0.11f, 0.86f)).gameObject.AddComponent<Image>();
            tick.sprite = _tickIcon;
            tick.color = Gold;
            tick.preserveAspect = true;
            _bannerWords = Label(_banner, 42, 0.12f, 0f, 0.98f, 1f);
            _banner.gameObject.SetActive(false);

            _count = Label(_safe, 300, 0.2f, 0.45f, 0.8f, 0.7f);
            Tone(_count, Color.white, Steel);
            _count.text = "";

            _readout = Label(_safe, 32, 0f, 0f, 1f, 0.03f);
            _readout.color = new Color(1f, 1f, 1f, 0.55f);
            Show(null);
        }

        private Text Name { get; set; }

        // ------------------------------------------------------------ building

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name).AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(Transform parent, int size, float left, float bottom, float right, float top)
        {
            var text = Rect(parent, "Label", new Vector2(left, bottom), new Vector2(right, top)).gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void Tone(Text text, Color top, Color bottom)
        {
            var tone = text.gameObject.AddComponent<TwoTone>();
            tone.Top = top;
            tone.Bottom = bottom;
            Heavy(text, 4f);
        }

        /// <summary>A dark outline and drop shadow, so words stand out on any background.</summary>
        private static void Heavy(Text text, float by)
        {
            foreach (Outline old in text.GetComponents<Outline>()) UnityEngine.Object.Destroy(old);
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.035f, 0.06f, 0.95f);
            outline.effectDistance = new Vector2(by, by);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.01f, 0.02f, 0.04f, 0.8f);
            shadow.effectDistance = new Vector2(0f, -by * 2f);
        }

        private Image Panel(Transform parent, float left, float bottom, float right, float top, Color color)
        {
            var image = Rect(parent, "Panel", new Vector2(left, bottom), new Vector2(right, top)).gameObject.AddComponent<Image>();
            image.sprite = _round;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private RectTransform Button(Transform parent, string words, float left, float bottom, float right, float top, out Text label)
        {
            Image back = Panel(parent, left, bottom, right, top, new Color(0.16f, 0.30f, 0.44f, 0.95f));
            label = Label(back.transform, 44, 0f, 0f, 1f, 1f);
            label.text = words;
            return back.rectTransform;
        }

        private GoalRow[] GoalRows(Transform parent, float left, float right, float top, float each)
        {
            var rows = new GoalRow[Goals.Shown];
            for (int i = 0; i < rows.Length; i++)
            {
                RectTransform area = Rect(parent, "Goal", new Vector2(left, top - i * each), new Vector2(right, top - i * each + each - 0.004f));
                Panel(area, 0f, 0f, 1f, 1f, new Color(0.11f, 0.15f, 0.21f, 0.85f)).pixelsPerUnitMultiplier = 1.6f;
                rows[i].Fill = Filling(area, Color.white);
                Text words = Label(area, 41, 0.035f, 0f, 0.80f, 1f), tally = Label(area, 41, 0.70f, 0f, 0.965f, 1f);
                words.alignment = TextAnchor.MiddleLeft;
                tally.alignment = TextAnchor.MiddleRight;
                tally.color = Lilac;
                Image tick = Rect(area, "Tick", new Vector2(0.90f, 0.12f), new Vector2(0.975f, 0.88f)).gameObject.AddComponent<Image>();
                tick.sprite = _tickIcon;
                tick.color = Gold;
                tick.preserveAspect = true;
                rows[i].Words = words;
                rows[i].Tally = tally;
                rows[i].Tick = tick;
            }
            return rows;
        }

        private Swatch MakeSwatch(int kind, int number, float left, float bottom)
        {
            var s = new Swatch();
            Looks.Look look = Looks.Get(kind, number);
            s.Area = Rect(_stashCard, "Swatch", new Vector2(left, bottom), new Vector2(left + 0.112f, bottom + 0.05f));
            s.Ring = Panel(s.Area, 0f, 0f, 1f, 1f, Gold);
            s.Main = Panel(s.Area, 0.06f, 0.08f, 0.94f, 0.92f, look.Main);
            s.Second = Panel(s.Area, 0.54f, 0.08f, 0.94f, 0.92f, look.Second);
            if (kind == Looks.Bolt)
            {
                // A little bolt on its own light.
                s.Main.color = Color.Lerp(look.Main, Color.black, 0.35f);
                s.Second.sprite = _boltIcon;
                s.Second.type = Image.Type.Simple;
                s.Second.preserveAspect = true;
                s.Second.rectTransform.anchorMin = new Vector2(0.2f, 0.14f);
                s.Second.rectTransform.anchorMax = new Vector2(0.8f, 0.86f);
                s.Second.color = Color.Lerp(look.Second, Color.white, 0.55f);
            }
            s.Lock = Label(s.Area, 42, 0f, 0f, 1f, 1f);
            Heavy(s.Lock, 3f);
            return s;
        }

        private void Choice(string words, float bottom, Func<bool> get, Action<bool> set)
        {
            RectTransform area = Rect(_settingsCard, words, new Vector2(0.09f, bottom), new Vector2(0.91f, bottom + 0.062f));
            Panel(area, 0f, 0f, 1f, 1f, new Color(1f, 1f, 1f, 0.07f));
            Text label = Label(area, 48, 0.05f, 0f, 0.7f, 1f);
            label.text = words;
            label.alignment = TextAnchor.MiddleLeft;
            Image back = Panel(area, 0.74f, 0.14f, 0.97f, 0.86f, Color.white);
            Text state = Label(back.transform, 44, 0f, 0f, 1f, 1f);
            _rows.Add(new Row { Area = area, State = state, Back = back, Get = get, Set = set });
        }

        /// <summary>A bar with a picture in front of it. Returns the part that fills up.</summary>
        private RectTransform Bar(Sprite icon, Color color, float bottom, out GameObject whole, out RectTransform picture)
        {
            RectTransform row = Rect(_safe, "Bar", new Vector2(0.24f, bottom), new Vector2(0.80f, bottom + 0.024f));
            Panel(row, 0f, 0f, 1f, 1f, Dark);
            RectTransform track = Rect(row, "Track", new Vector2(0.012f, 0.16f), new Vector2(0.988f, 0.84f));
            RectTransform fill = Filling(track, color);
            picture = Rect(row, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            picture.sizeDelta = new Vector2(74f, 74f);
            picture.anchoredPosition = new Vector2(-26f, 0f);
            var image = picture.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.color = color;
            var edge = picture.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.02f, 0.035f, 0.06f, 0.95f);
            edge.effectDistance = new Vector2(4f, 4f);
            whole = row.gameObject;
            return fill;
        }

        private RectTransform Filling(Transform track, Color color)
        {
            var fill = Rect(track, "Fill", Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            fill.sprite = _round;
            fill.type = Image.Type.Sliced;
            fill.color = color;
            fill.pixelsPerUnitMultiplier = 2.4f;
            fill.raycastTarget = false;
            return fill.rectTransform;
        }

        /// <summary>A small white picture made from a rule that says what is inside, from -1 to 1 each way.</summary>
        private static Sprite Drawn(int size, int border, Func<Vector2, bool> inside)
        {
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int k = 0; k < 16; k++)
                        if (inside(new Vector2((x + (k % 4 + 0.5f) / 4f) / size * 2f - 1f, (y + (k / 4 + 0.5f) / 4f) / size * 2f - 1f))) hit++;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 16));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }

        private static bool Inside(Vector2 p, params float[] corners)
        {
            for (int i = 0; i < corners.Length; i += 2)
            {
                int j = (i + 2) % corners.Length;
                float dx = corners[j] - corners[i], dy = corners[j + 1] - corners[i + 1];
                if (dx * (p.y - corners[i + 1]) - dy * (p.x - corners[i]) > 0f) return false;
            }
            return true;
        }

        // ------------------------------------------------------------ what to show

        /// <summary>Keeps everything clear of the notch, Dynamic Island and home bar.</summary>
        public void FitScreen(Rect area)
        {
            if (area == _lastSafeArea || Screen.width == 0 || Screen.height == 0) return;
            _lastSafeArea = area;
            _safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            _safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        private void Show(RectTransform card)
        {
            _card = card;
            _titleCard.gameObject.SetActive(card == _titleCard);
            _endCard.gameObject.SetActive(card == _endCard);
            _pauseCard.gameObject.SetActive(card == _pauseCard);
            _settingsCard.gameObject.SetActive(false);
            _stashCard.gameObject.SetActive(false);
            _pauseButton.gameObject.SetActive(card == null);
            _skipButton.gameObject.SetActive(card == null && _lesson);
            _hint.gameObject.SetActive(card == null && _hinting);
            if (card != null) { _banner.gameObject.SetActive(false); _bannerLeft = 0f; }
            _count.text = "";
            _score.enabled = card == null || card == _pauseCard;
            if (card != null) Pop("", 0f);
        }

        public void ShowTitle(string name)
        {
            Name.text = name;
            Show(_titleCard);
            Charge(-1f);
        }

        /// <summary>The title's line about this week: the best run so far (0 = none) and how long the course stays.</summary>
        public void Week(int best, string left)
        {
            _week.text = (best > 0 ? "Best " + best + " m.  " : "") + "New course in " + left;
        }

        public void ShowRun(bool lesson = false) { _lesson = lesson; if (!lesson) _hinting = false; Show(null); }

        /// <summary>The last moments of a pause: 3, 2, 1. 0 takes the number away.</summary>
        public void Countdown(int number)
        {
            if (_card == _pauseCard) Show(null);
            string words = number > 0 ? number.ToString() : "";
            if (_count.text != words) _count.text = words;
        }

        /// <summary>The run is over: nothing left to pause or skip.</summary>
        public void RunOver()
        {
            _pauseButton.gameObject.SetActive(false);
            _skipButton.gameObject.SetActive(false);
            Hint(null, null, Vector2.zero);
        }

        /// <summary>The goals, wherever they are on show.</summary>
        public void ShowGoals(Goals goals)
        {
            _reached = goals.Reached;
            foreach (GoalRow[] rows in new[] { _titleGoals, _endGoals, _pauseGoals })
                for (int i = 0; i < rows.Length; i++)
                {
                    bool done = goals.Done(i);
                    rows[i].Words.text = goals.Words(i);
                    rows[i].Words.color = done ? Gold : Color.white;
                    rows[i].Tally.text = done ? "" : goals.Tally(i);
                    rows[i].Tick.enabled = done;
                    Fill(rows[i].Fill, goals.Progress(i) / (float)goals.Needed(i));
                    rows[i].Fill.GetComponent<Image>().color = done ? new Color(0.16f, 0.46f, 0.38f, 0.9f) : new Color(0.22f, 0.40f, 0.60f, 0.75f);
                }
        }

        /// <summary>Says for a moment that a goal has been reached.</summary>
        public void Banner(string words)
        {
            _bannerWords.text = words;
            _bannerLeft = 2.4f;
            _banner.gameObject.SetActive(_card == null);
        }

        /// <summary>The lesson's advice, with an arrow that shows the swipe. No words = no advice.</summary>
        public void Hint(string words, string why, Vector2 way)
        {
            bool show = words != null;
            if (show && _hintWords.text != words) _hintWords.text = words;
            if (show && _hintWhy.text != why) _hintWhy.text = why;
            _arrowWay = way;
            if (show) Pop("", 0f);
            if (_hinting == show) return;
            _hinting = show;
            _hint.gameObject.SetActive(show && _card == null);
            _time = 0f;
        }

        // ------------------------------------------------------------ the stash

        public bool StashOpen { get { return _stashCard.gameObject.activeSelf; } }

        private void OpenStash()
        {
            _titleCard.gameObject.SetActive(false);
            _stashCard.gameObject.SetActive(true);
            int left = Looks.ToGo(_reached);
            _stashSay.text = left == 0 ? "Everything is open!" : left == 1 ? "1 more goal opens the next one" : left + " more goals open the next one";
            FillStash();
            if (Dressed != null) Dressed(-1);
        }

        private void FillStash()
        {
            _stashCount.text = _reached == 1 ? "1 goal reached" : _reached + " goals reached";
            for (int kind = 0; kind < Looks.Kinds; kind++)
                for (int i = 0; i < Looks.Each; i++)
                {
                    Looks.Look look = Looks.Get(kind, i);
                    bool open = _reached >= look.Goals;
                    Swatch s = _swatches[kind, i];
                    s.Ring.enabled = Looks.Chosen(kind) == i;
                    s.Lock.text = open ? "" : look.Goals.ToString();
                    s.Main.color = Dimmed(s.Main.color, open);
                    s.Second.color = Dimmed(s.Second.color, open);
                }
        }

        private static Color Dimmed(Color c, bool open) { c.a = open ? 1f : 0.28f; return c; }

        private bool TapStash(Vector2 at)
        {
            for (int kind = 0; kind < Looks.Kinds; kind++)
                for (int i = 0; i < Looks.Each; i++)
                {
                    if (!On(_swatches[kind, i].Area, at, 6f)) continue;
                    Looks.Look look = Looks.Get(kind, i);
                    int left = look.Goals - _reached;
                    if (left > 0) _stashSay.text = look.Name + ": " + left + (left == 1 ? " more goal" : " more goals");
                    else
                    {
                        Looks.Choose(kind, i);
                        _stashSay.text = look.Name;
                        if (Dressed != null) Dressed(kind);
                    }
                    FillStash();
                    if (Changed != null) Changed();
                    return true;
                }
            RectTransform card = (RectTransform)_stashCard.GetChild(0);
            // Between two swatches nothing happens; Close, or anywhere outside the card, closes it.
            if (On(card, at, 0f) && !On((RectTransform)_stashCard.GetChild(_stashCard.childCount - 1), at)) return true;
            _stashCard.gameObject.SetActive(false);
            _titleCard.gameObject.SetActive(true);
            _closedAt = Time.unscaledTime;
            if (Dressed != null) Dressed(-1);
            if (Changed != null) Changed();
            return true;
        }

        public void ShowPause() { Show(_pauseCard); }

        public void ShowEnd(int score, string reason, string taunt, string best, bool record, string other, int toBeat)
        {
            Show(_endCard);
            _endTitle.text = reason;
            _endSwitchWords.text = other;
            _endScore.text = score + " m";
            _endWords.text = taunt;
            _endBest.text = best;
            _endBest.color = record ? Gold : Color.white;
            _soClose.gameObject.SetActive(toBeat > 0);
            if (toBeat <= 0) return;
            float whole = Mathf.Max(score, toBeat), mark = toBeat / whole;
            Fill(_soCloseFill, score / whole);
            _soCloseMark.anchorMin = new Vector2(mark - 0.008f, -0.35f);
            _soCloseMark.anchorMax = new Vector2(mark + 0.008f, 1.35f);
            // Only ever the true distance.
            if (!record && toBeat - score <= toBeat / 5) _endBest.text = score == toBeat ? "Level with your best!" : "Only " + (toBeat - score) + " m from your best!";
        }

        public bool SettingsOpen { get { return _settingsCard.gameObject.activeSelf; } }

        public void OpenSettings()
        {
            if (_card != null) _card.gameObject.SetActive(false);
            _settingsCard.gameObject.SetActive(true);
            Refresh();
        }

        private void Refresh()
        {
            foreach (Row row in _rows)
            {
                bool on = row.Get();
                row.State.text = on ? "On" : "Off";
                row.Back.color = on ? new Color(0.20f, 0.62f, 0.52f) : new Color(0.24f, 0.28f, 0.33f);
            }
        }

        /// <summary>True if the tap was meant for a button, so it must not start a run.</summary>
        public bool Tap(Vector2 at)
        {
            if (SettingsOpen)
            {
                foreach (Row row in _rows)
                    if (On(row.Area, at)) { row.Set(!row.Get()); Refresh(); if (Changed != null) Changed(); return true; }
                if (On(_lessonButton, at)) { _settingsCard.gameObject.SetActive(false); if (Lessoned != null) Lessoned(); return true; }
                if (_card != null) _card.gameObject.SetActive(true);
                _closedAt = Time.unscaledTime;
                _settingsCard.gameObject.SetActive(false);      // the Close button, or anywhere else
                if (Changed != null) Changed();
                return true;
            }
            if (StashOpen) return TapStash(at);
            // The second half of a double tap on Close must not start a run.
            if (Time.unscaledTime - _closedAt < 0.35f) return true;
            if (On(_titleSwitch, at) || On(_endSwitch, at)) { Switched(); return true; }
            if (On(_pauseButton, at)) { Paused(); return true; }
            if (On(_skipButton, at)) { Skipped(); return true; }
            if (On(_endHome, at) || On(_pauseHome, at)) { _closedAt = Time.unscaledTime; if (Changed != null) Changed(); GoneHome(); return true; }
            if (On(_titleStash, at)) { OpenStash(); if (Changed != null) Changed(); return true; }
            if (!On(_titleSettings, at) && !On(_endSettings, at) && !On(_pauseSettings, at)) return false;
            OpenSettings();
            if (Changed != null) Changed();
            return true;
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: taps the title's Settings button, then Close twice. Says what went wrong, or nothing.</summary>
        public string TryButtons()
        {
            ShowTitle("TEST");
            Vector2 button = RectTransformUtility.WorldToScreenPoint(null, _titleSettings.TransformPoint(_titleSettings.rect.center));
            if (!Tap(button) || !SettingsOpen) return "the Settings button did not open the settings";
            foreach (Row row in _rows)
            {
                bool was = row.Get();
                Vector2 at = RectTransformUtility.WorldToScreenPoint(null, row.Area.TransformPoint(row.Area.rect.center));
                if (!Tap(at) || row.Get() == was) return row.Area.name + " did not switch";
                if (!Tap(at) || row.Get() != was) return row.Area.name + " did not switch back";
            }
            if (!Tap(new Vector2(1f, 1f)) || SettingsOpen) return "the settings did not close";
            if (!Tap(new Vector2(1f, 1f))) return "a double tap on Close would start a run";
            _closedAt = -10f;
            if (Tap(new Vector2(1f, 1f))) return "a tap outside the buttons does not start a run";
            return null;
        }
#endif

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: taps the middle of a button. False if it is not on show or did nothing.</summary>
        public bool Press(string name)
        {
            RectTransform button = null;
            switch (name)
            {
                case "stash": button = _titleStash; break;
                case "pause": button = _pauseButton; break;
                case "skip": button = _skipButton; break;
                case "lesson": button = _lessonButton; break;
                case "settings": button = _pauseSettings; break;
                case "home": button = _endHome.gameObject.activeInHierarchy ? _endHome : _pauseHome; break;
                case "close": button = (RectTransform)_stashCard.GetChild(_stashCard.childCount - 1); break;
            }
            _closedAt = -10f;
            return button != null && button.gameObject.activeInHierarchy && Tap(Centre(button));
        }

        public bool PressLook(int kind, int number) { return Tap(Centre(_swatches[kind, number].Area)); }

        private static Vector2 Centre(RectTransform area) { return RectTransformUtility.WorldToScreenPoint(null, area.TransformPoint(area.rect.center)); }

        /// <summary>For the PC check: taps the middle of the Practice or Weekly course button now on show.</summary>
        public bool PressSwitch()
        {
            RectTransform button = _titleSwitch.gameObject.activeInHierarchy ? _titleSwitch : _endSwitch;
            return Tap(RectTransformUtility.WorldToScreenPoint(null, button.TransformPoint(button.rect.center)));
        }
#endif

        private static bool On(RectTransform area, Vector2 at, float spare = 24f)
        {
            if (!area.gameObject.activeInHierarchy) return false;
            // A little larger than it looks, for thumbs.
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, at, null, out local);
            Rect r = area.rect;
            return local.x > r.xMin - Mathf.Min(spare, 7f) && local.x < r.xMax + Mathf.Min(spare, 7f) && local.y > r.yMin - Mathf.Min(spare, 14f) && local.y < r.yMax + Mathf.Min(spare, 6f);
        }

        public void Score(int metres)
        {
            if (metres == _shownScore) return;
            _shownScore = metres;
            _score.text = metres + " m";
        }

        /// <summary>Bolt charge: 1 = full, up to 2 when held on to. Below 0 hides the bar.</summary>
        public void Charge(float amount)
        {
            if (_charge.activeSelf != amount >= 0f) _charge.SetActive(amount >= 0f);
            _amount = amount;
            if (amount < 0f) RingWorth(0);
            Fill(_chargeFill, amount);
            Fill(_extraFill, amount - 1f);
            _chargeColor.color = Color.Lerp(new Color(0.25f, 0.55f, 1f), new Color(0.75f, 0.93f, 1f), amount);
        }

        /// <summary>Shows how many times the usual metres the rings pay. 0 hides it.</summary>
        public void RingWorth(int times)
        {
            if (times == _worthShown) return;
            _worthShown = times;
            _worth.text = times == 0 ? "" : times == 1 ? "x1" : times == 2 ? "x2" : "x3";
        }

        private static void Fill(RectTransform fill, float amount)
        {
            fill.gameObject.SetActive(amount > 0.01f);
            fill.anchorMax = new Vector2(Mathf.Clamp(amount, 0.06f, 1f), 1f);
        }

        public void Danger(float left)
        {
            bool show = left > 0f;
            if (_danger.activeSelf != show) _danger.SetActive(show);
            if (show) Fill(_dangerFill, left);
        }

        /// <summary>A short word of praise or advice that fades by itself.</summary>
        public void Pop(string text, float seconds)
        {
            _pop.text = text;
            _popFits = text.Length == 0 ? 2f : 0.97f * _pop.rectTransform.rect.width / _pop.preferredWidth;     // long words must not bounce off the screen
            _popLeft = _popFor = seconds;
            Animate(0f);
        }

        public bool Popping { get { return _popLeft > 0f; } }

        public void Animate(float dt)
        {
            _time += dt;
            float beat = 1f + (Choices.Calm ? 0f : 0.045f * Mathf.Sin(_time * 5f));
            _titleTap.rectTransform.localScale = Vector3.one * beat;
            _endTap.rectTransform.localScale = Vector3.one * beat;
            // The little bolt throbs once it is full.
            _chargeIcon.localScale = Vector3.one * (_amount >= 1f ? 1.2f + (Choices.Calm ? 0f : 0.12f * Mathf.Sin(_time * 11f)) : 1f);

            if (_hinting && _hint.gameObject.activeSelf)
            {
                // The arrow travels the way the finger should, then starts again.
                float t = Choices.Calm ? 0.5f : Mathf.Repeat(_time * 1.05f, 1f), ease = 1f - (1f - t) * (1f - t);
                _arrow.anchoredPosition = _arrowWay * ((ease - 0.5f) * 260f);
                _arrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(_arrowWay.x, _arrowWay.y) * Mathf.Rad2Deg);
                _arrow.GetComponent<Image>().color = new Color(1f, 0.86f, 0.46f, _arrowWay == Vector2.zero ? 0f : Choices.Calm ? 1f : Mathf.Clamp01(Mathf.Min(t * 6f, (1f - t) * 4f)));
            }
            if (_bannerLeft > 0f)
            {
                _bannerLeft -= dt;
                float since = 2.4f - _bannerLeft, large = Choices.Calm ? 1f : 1f - 0.25f * Mathf.Exp(-since * 9f) * Mathf.Cos(since * 20f);
                _banner.localScale = new Vector3(large, large * Mathf.Clamp01(_bannerLeft / 0.18f), 1f);
                if (_bannerLeft <= 0f) _banner.gameObject.SetActive(false);
            }

            if (_popLeft <= 0f) return;
            _popLeft -= dt;
            Color c = Color.white;
            c.a = Mathf.Clamp01(_popLeft / 0.25f);
            _pop.color = c;
            // Springs in, then settles.
            float age = _popFor - _popLeft;
            float size = Choices.Calm ? 1f : 1f + 0.45f * Mathf.Exp(-age * 9f) * Mathf.Cos(age * 24f);
            _pop.rectTransform.localScale = Vector3.one * Mathf.Min(size, _popFits);
            if (_popLeft <= 0f) _pop.text = "";
        }

        public void Readout(string text) { _readout.text = text; }
    }
}
