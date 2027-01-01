using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>
    /// Everything written on the screen: score, bars, title, end card and the settings card. Storm glass with thin
    /// electric edges. Pale blue is the thief's own electricity, gold is a reward, violet is the cloud.
    /// Sizes are in units of which the screen is at least 1000 wide, so about 2.5 to a point on an iPhone.
    /// </summary>
    public sealed partial class Hud
    {
        private const float Wide = 1000f, Edge = 24f;
        private const float TapHigh = 112f, CallHigh = 128f;            // a thumb needs 44 points: 109 on most iPhones

        private static readonly Color Gold = new Color(1f, 0.80f, 0.36f), Pale = new Color(0.90f, 0.95f, 1f), Ice = new Color(0.55f, 0.84f, 1f);
        private static readonly Color Cyan = new Color(0.33f, 0.84f, 1f), Violet = new Color(0.74f, 0.58f, 1f), Quiet = new Color(0.66f, 0.76f, 0.87f);
        private static readonly Color Ink = new Color(0.012f, 0.03f, 0.065f);
        private static readonly Color GlassTop = new Color(0.115f, 0.175f, 0.265f, 0.87f), GlassLow = new Color(0.03f, 0.05f, 0.088f, 0.93f);

        private readonly Font _storm, _plain;       // big lettering, and small text
        private readonly HudArt _art;
        private readonly RectTransform _safe, _middle;
        private readonly Text _score, _metres, _pop, _readout;
        private readonly float _digit;   // how wide each figure of the score is
        private int _digits;
        private readonly RectTransform _titleCard, _endCard, _pauseCard, _settingsCard;
        private readonly Text _endTitle, _endScore, _endSays, _endWho, _endBest, _week, _endSwitchWords;
        private readonly RectTransform _weekPill;
        private readonly Image _endIcon, _endLine, _endTail;
        private readonly GameObject _endEyes;
        private readonly Call[] _calls;
        private readonly Gauge _charge, _danger;
        private readonly RectTransform _extraFill, _soClose, _soCloseFill, _soCloseMark, _arc;
        private readonly Image _chargeColor, _worthLine;
        private readonly CanvasRenderer _arcLight, _worthGlow;
        private readonly RectTransform _worthBadge;
        private readonly Text _worth;
        private int _worthShown = -1, _glowing = -1;
        private readonly RectTransform _titleSettings, _endSettings, _pauseSettings, _titleSwitch, _endSwitch;
        private readonly List<Row> _rows = new List<Row>();
        private readonly RectTransform _titleStash, _endHome, _pauseHome, _lessonButton, _stashCard, _stashPanel, _stashClose, _pauseButton, _skipButton, _hint, _arrow, _banner, _warning;
        private readonly Image _arrowColor;
        private readonly CanvasGroup _warningFade;
        private readonly CanvasRenderer _warningGlow;
        private readonly Text _hintWords, _hintWhy, _bannerWords, _count, _stashSay, _stashCount, _warningWords;
        private readonly GoalRow[] _titleGoals, _endGoals, _pauseGoals;
        private readonly Swatch[,] _swatches = new Swatch[Looks.Kinds, Looks.Each];
        private Vector2 _arrowWay;
        private float _bannerLeft, _warningLeft;
        private bool _hinting, _lesson;
        private string _hintShown;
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

        /// <summary>One goal: words, how far along it is, and a thin bar under them.</summary>
        private struct GoalRow
        {
            public Text Words, Tally;
            public RectTransform Fill;
            public Image Color, Tick;
        }

        private struct Swatch
        {
            public RectTransform Area;
            public Image Main, Second;
            public GameObject Chosen;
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

        /// <summary>"Tap to run": it looks like a button, but a tap anywhere does the same.</summary>
        private struct Call
        {
            public RectTransform Area;
            public CanvasRenderer Glow;
        }

        /// <summary>A bar with a picture in front of it.</summary>
        private struct Gauge
        {
            public GameObject Whole;
            public RectTransform Track, Fill, Icon;
            public Image Glow;
        }

        /// <summary>With a server there are ranks to show; without one, nothing hints at them.</summary>
        public Hud(Transform root, Online online)
        {
            _online = online.On ? online : null;
            var go = new GameObject("Hud");
            go.transform.SetParent(root, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Wide, 1600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            _storm = Resources.Load<Font>("Fonts/ZapnapperStorm");
            _plain = Resources.Load<Font>("Fonts/Inter-SemiBold");
            _art = new HudArt();
            Text words;

            // Everything stands in one column as wide as a phone, also on a wide screen.
            _safe = Stretch(go.transform, "Safe area");
            _middle = Rect(_safe, "Column", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f));
            _middle.sizeDelta = new Vector2(Wide, 0f);

            // The figures and their small m stand apart, so that counting only ever changes the figures.
            _score = Big(_middle, 150, 0f, 2f, 800f, 150f, TextAnchor.MiddleRight);
            _metres = Big(_middle, 84, 0f, 27f, 100f, 150f, TextAnchor.MiddleLeft);
            foreach (Text part in new[] { _score, _metres })
            {
                Tone(part, Color.white, new Color(0.74f, 0.89f, 1f));
                Heavy(part, 4.5f);
            }
            _score.text = "0";
            _digit = _score.preferredWidth;
            _metres.text = "m";

            _charge = Bar(_art.Bolt, 220f, 164f, 560f, 36f, 80f, Cyan, _art.Bar);
            _chargeColor = _charge.Fill.GetComponent<Image>();
            // Charge held past full is drawn over the full bar, in gold.
            _extraFill = Filling(_charge.Track, _art.Bar.Fill, Color.white, new Color(1f, 0.90f, 0.62f), new Color(1f, 0.66f, 0.18f));
            _extraFill.gameObject.SetActive(false);
            for (int i = 1; i < 4; i++)
            {
                Image notch = Picture(_charge.Track, _art.Hair, 0f, 0f, 0f, 0f, new Color(0.02f, 0.05f, 0.09f, 0.45f));
                notch.type = Image.Type.Sliced;
                Pin(notch.rectTransform, new Vector2(i * 0.25f, 0f), new Vector2(i * 0.25f, 1f), 1.6f, 0f);
            }
            Image arc = Picture(_charge.Track, _art.Arc, 0f, 0f, 0f, 0f, Color.white);
            _arc = arc.rectTransform;
            Pin(_arc, Vector2.zero, Vector2.one, 6f, 13f);
            _arcLight = arc.canvasRenderer;
            arc.gameObject.SetActive(false);

            _worthBadge = Box(_charge.Whole.transform, "Rings", 588f, -18f, 104f, 72f);
            _worthGlow = Layer(_worthBadge, _art.Button.Glow, _art.Button.Spill, Color.white).canvasRenderer;
            Layer(_worthBadge, _art.Button.Fill, 0f, new Color(0.03f, 0.055f, 0.095f, 0.88f));
            _worthLine = Layer(_worthBadge, _art.Button.Line, 0f, Color.white);
            _worth = Big(_worthBadge, 56, 0f, 0f, 104f, 72f);

            _danger = Bar(_art.Cloud, 220f, 229f, 560f, 24f, 58f, Violet, _art.Bar);
            _danger.Whole.SetActive(false);

            _warning = Warning(out _warningFade, out _warningGlow, out _warningWords);

            _pop = Big(_middle, 84, 16f, 404f, Wide - 32f, 96f);
            Tone(_pop, Color.white, Gold);
            Heavy(_pop, 4f);

            // Title: the course on a small badge, the name and its line on top, then goals and buttons at the bottom, the scene in between.
            _titleCard = Stretch(_middle, "Title");
            _weekPill = Box(_titleCard, "Week", 200f, 12f, 600f, 62f);
            Layer(_weekPill, _art.Pill.Fill, 0f, new Color(0.06f, 0.10f, 0.16f, 0.62f));
            Shade(Layer(_weekPill, _art.Pill.Line, 0f, Color.white), Fade(Cyan, 0.75f), Fade(Cyan, 0.30f));
            _week = Small(_weekPill, 30, 0f, 0f, 0f, 0f);
            Pin(_week.rectTransform, Vector2.zero, Vector2.one, 0f, 0f);
            _week.color = Pale;

            Image haze = Picture(_titleCard, _art.Halo, 20f, 20f, Wide - 40f, 340f, new Color(0.20f, 0.60f, 1f, 0.22f));
            haze.raycastTarget = false;
            Text name = Big(_titleCard, 206, 0f, 88f, Wide, 200f);
            name.text = "";
            Tone(name, Color.white, new Color(0.40f, 0.76f, 1f));
            Heavy(name, 5f);
            Name = name;
            Text line = Small(_titleCard, 40, 150f, 296f, 700f, 54f);
            line.text = "You stole its lightning. Run!";
            line.color = Pale;
            Heavy(line, 2.5f);
            // A thin thread of light on each side of the line.
            for (int side = -1; side < 2; side += 2)
                Picture(_titleCard, _art.Fade, 500f + side * 385f - 90f, 321f, 180f, 4f, Fade(Cyan, 0.9f));

            RectTransform low = Low(_titleCard, "Title buttons", 606f);
            RectTransform goals = Glass(low, Edge, 0f, Wide - 2f * Edge, 232f, 0.94f, Cyan, Cyan, 0.4f);
            _titleGoals = GoalRows(goals, 34f, 16f, Wide - 2f * Edge - 68f);
            Call run = Calling(low, "Tap to run", Edge, 254f, Wide - 2f * Edge);
            int across = _online != null ? 4 : 3;
            float third = (Wide - 2f * Edge - (across - 1) * 16f) / across;
            _titleSwitch = Button(low, "Practice", Edge, 402f, third, TapHigh, out words);
            if (_online != null) _titleRanks = Button(low, "Ranks", Edge + third + 16f, 402f, third, TapHigh, out words);
            _titleStash = Button(low, "Stash", Edge + (across - 2) * (third + 16f), 402f, third, TapHigh, out words);
            _titleSettings = Button(low, "Settings", Edge + (across - 1) * (third + 16f), 402f, third, TapHigh, out words);
            Moves(low, 538f);

            // The end of a run: how it ended, how far, how close to the best, and the cloud's last word.
            const float inner = Wide - 2f * Edge - 2f * 40f;
            _endCard = Stretch(_middle, "End");
            RectTransform end = Glass(Low(_endCard, "End card", 826f), Edge, 0f, Wide - 2f * Edge, 826f, 1f, Cyan, Gold);
            _endTitle = Small(end, 38, 40f, 34f, inner, 52f);
            _endTitle.color = Quiet;
            _endScore = Big(end, 184, 40f, 88f, inner, 176f);
            Tone(_endScore, Color.white, Gold);
            Heavy(_endScore, 4f);
            _endBest = Small(end, 40, 40f, 272f, inner, 54f);
            // How far this run came towards the best one, with a mark at the best.
            _soClose = Box(end, "So close", 160f, 340f, inner - 240f, 14f);
            Layer(_soClose, _art.Hair, 0f, new Color(1f, 1f, 1f, 0.14f));
            _soCloseFill = Filling(_soClose, _art.Hair, Cyan);
            _soCloseMark = Filling(_soClose, _art.Hair, Gold);

            // The cloud speaks from a balloon of its own.
            Picture(end, _art.Halo, 26f, 368f, 176f, 160f, Fade(Violet, 0.42f));
            _endIcon = Picture(end, _art.Cloud, 48f, 382f, 132f, 132f, Color.white);
            Image eyes = Picture(_endIcon.transform, _art.Eyes, 0f, 0f, 132f, 132f, new Color(0.88f, 0.99f, 1f));
            _endEyes = eyes.gameObject;
            RectTransform balloon = Box(end, "Balloon", 214f, 384f, inner - 174f, 128f);
            _endTail = Picture(balloon, _art.Tail, -26f, 46f, 34f, 36f, Violet);
            Layer(balloon, _art.Button.Fill, 0f, new Color(0.105f, 0.085f, 0.20f, 0.97f));
            _endLine = Layer(balloon, _art.Button.Line, 0f, Violet);
            _endWho = Small(balloon, 26, 32f, 14f, inner - 238f, 36f, TextAnchor.MiddleLeft);
            _endSays = Small(balloon, 38, 32f, 52f, inner - 238f, 56f, TextAnchor.MiddleLeft);

            Call again = Calling(end, "Tap to run again", 40f, 540f, inner);
            third = (inner - 2f * 16f) / 3f;
            _endSwitch = Button(end, "Practice", 40f, 686f - 2f, third, TapHigh - 6f, out _endSwitchWords);
            _endHome = Button(end, "Home", 40f + third + 16f, 686f - 2f, third, TapHigh - 6f, out words);
            // With ranks to look at, the settings are one tap further away, behind Home.
            RectTransform last = Button(end, _online != null ? "Ranks" : "Settings", 40f + 2f * (third + 16f), 686f - 2f, third, TapHigh - 6f, out words);
            if (_online != null) _endRanks = last; else _endSettings = last;
            foreach (RectTransform one in new[] { _endSwitch, _endHome, last }) one.GetComponentInChildren<Text>().fontSize = 40;     // "Weekly course" is long
            _endGoals = GoalRows(Glass(_endCard, Edge, 10f, Wide - 2f * Edge, 232f, 0.94f, Cyan, Cyan, 0.4f), 34f, 16f, Wide - 2f * Edge - 68f);

            _pauseCard = Stretch(_middle, "Pause");
            RectTransform pause = Glass(Centred(_pauseCard, "Pause card", 694f), Edge, 0f, Wide - 2f * Edge, 694f, 1f, Cyan, Cyan);
            Heading(pause, "Paused", 34f);
            _pauseGoals = GoalRows(pause, 40f, 164f, inner);
            Call back = Calling(pause, "Tap to carry on", 40f, 392f, inner);
            _pauseHome = Button(pause, "Home", 40f, 542f, inner * 0.5f - 8f, TapHigh, out words);
            _pauseSettings = Button(pause, "Settings", 40f + inner * 0.5f + 8f, 542f, inner * 0.5f - 8f, TapHigh, out words);

            _settingsCard = Stretch(_middle, "Settings");
            RectTransform settings = Glass(Centred(_settingsCard, "Settings card", 786f), Edge, 0f, Wide - 2f * Edge, 786f, 1.1f, Cyan, Cyan);
            Heading(settings, "Settings", 34f);
            Choice(settings, "Music", 164f, () => Choices.Music, v => Choices.Music = v);
            Choice(settings, "Sounds", 284f, () => Choices.Sound, v => Choices.Sound = v);
            Choice(settings, "Vibration", 404f, () => Choices.Vibration, v => Choices.Vibration = v);
            Choice(settings, "Reduced motion", 524f, () => Choices.Calm, v => Choices.Calm = v);
            _lessonButton = Button(settings, "Play lesson", 40f, 642f, inner * 0.5f - 8f, 108f, out words);
            Button(settings, "Close", 40f + inner * 0.5f + 8f, 642f, inner * 0.5f - 8f, 108f, out words);

            // The stash: three rows of looks, low enough to leave the thief in view.
            _stashCard = Stretch(_middle, "Stash");
            _stashPanel = Glass(Low(_stashCard, "Stash card", 584f), Edge, 0f, Wide - 2f * Edge, 584f, 1f, Cyan, Cyan);
            Text stash = Big(_stashPanel, 66, 40f, 26f, 400f, 68f, TextAnchor.MiddleLeft);
            stash.text = "STASH";
            Tone(stash, Color.white, Ice);
            _stashCount = Small(_stashPanel, 34, 400f, 30f, inner - 360f, 60f, TextAnchor.MiddleRight);
            _stashCount.color = Gold;
            for (int kind = 0; kind < Looks.Kinds; kind++)
            {
                float top = 112f + kind * 112f;
                Text title = Small(_stashPanel, 38, 40f, top, 190f, 98f, TextAnchor.MiddleLeft);
                title.text = Looks.KindNames[kind];
                title.color = Pale;
                for (int i = 0; i < Looks.Each; i++) _swatches[kind, i] = MakeSwatch(kind, i, 40f + inner - (Looks.Each - i) * 138f + 14f, top);
            }
            _stashSay = Small(_stashPanel, 34, 40f, 456f, inner - 270f, 96f, TextAnchor.MiddleLeft);
            _stashSay.color = Pale;
            _stashClose = Button(_stashPanel, "Close", 40f + inner - 248f, 450f, 248f, 108f, out words);

            // While running: pause, the lesson's advice, and word of a goal that was reached.
            _pauseButton = Box(_safe, "Pause button", Edge, 10f, TapHigh, TapHigh);
            Pane(_pauseButton, 0.62f);
            for (int side = 0; side < 2; side++)
            {
                Image bar = Picture(_pauseButton, _art.Hair, 37f + side * 25f, 34f, 13f, 44f, Pale);
                bar.type = Image.Type.Sliced;
            }
            _skipButton = Button(_safe, "Skip", 0f, 10f, 150f, TapHigh, out words);
            _skipButton.anchorMin = _skipButton.anchorMax = Vector2.one;
            _skipButton.anchoredPosition = new Vector2(-Edge - 75f, _skipButton.anchoredPosition.y);

            _hint = Stretch(_middle, "Hint");
            RectTransform advice = Glass(_hint, 60f, 290f, Wide - 120f, 200f, 1f, Cyan, Cyan);
            _hintWords = Big(advice, 92, 20f, 26f, Wide - 160f, 92f);
            Tone(_hintWords, Color.white, Gold);
            Heavy(_hintWords, 3f);
            _hintWhy = Small(advice, 38, 20f, 124f, Wide - 160f, 52f);
            _hintWhy.color = Pale;
            _arrow = Rect(_hint, "Arrow", new Vector2(0.5f, 0.23f), new Vector2(0.5f, 0.23f));
            _arrow.sizeDelta = new Vector2(190f, 190f);
            _arrowColor = _arrow.gameObject.AddComponent<Image>();
            _arrowColor.sprite = _art.Arrow;
            _arrowColor.raycastTarget = false;
            Rim(_arrowColor, 5f);

            _banner = Box(_middle, "Banner", 50f, 508f, Wide - 100f, 92f);
            Layer(_banner, _art.Button.Glow, _art.Button.Spill, Fade(Gold, 0.40f));
            Layer(_banner, _art.Button.Fill, 0f, new Color(0.045f, 0.07f, 0.115f, 0.93f));
            Layer(_banner, _art.Button.Line, 0f, Gold);
            Picture(_banner, _art.Tick, 30f, 20f, 52f, 52f, Gold);
            _bannerWords = Small(_banner, 38, 98f, 0f, Wide - 220f, 92f);
            _banner.gameObject.SetActive(false);

            _count = Big(Centred(_middle, "Count", 700f), 380, 0f, 0f, Wide, 380f);
            Tone(_count, Color.white, Cyan);
            Heavy(_count, 7f);
            _count.text = "";

            _readout = Label(_safe, _plain, 23, TextAnchor.MiddleCenter);
            Pin(_readout.rectTransform, Vector2.zero, new Vector2(1f, 0f), 0f, 0f);
            _readout.rectTransform.offsetMin = new Vector2(0f, 2f);
            _readout.rectTransform.offsetMax = new Vector2(0f, 32f);
            _readout.color = new Color(1f, 1f, 1f, 0.45f);
            _calls = new[] { run, again, back };
            if (_online != null) MakeBoard();
            RingWorth(0);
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

        private static RectTransform Stretch(Transform parent, string name) { return Rect(parent, name, Vector2.zero, Vector2.one); }

        /// <summary>A box measured from the upper left corner of what it stands in.</summary>
        private static RectTransform Box(Transform parent, string name, float left, float top, float width, float height)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left + width * 0.5f, -top - height * 0.5f);
            return rect;
        }

        /// <summary>Spans part of its parent, and reaches this much further on every side.</summary>
        private static void Pin(RectTransform rect, Vector2 min, Vector2 max, float wider, float higher)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(-wider, -higher);
            rect.offsetMax = new Vector2(wider, higher);
        }

        /// <summary>A box as wide as the column that stands at the bottom, just above the line with the test numbers.</summary>
        private static RectTransform Low(Transform parent, string name, float height)
        {
            RectTransform rect = Rect(parent, name, Vector2.zero, new Vector2(1f, 0f));
            rect.offsetMin = new Vector2(0f, 38f);
            rect.offsetMax = new Vector2(0f, 38f + height);
            return rect;
        }

        private static RectTransform Centred(Transform parent, string name, float height)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
            rect.offsetMin = new Vector2(0f, -height * 0.5f);
            rect.offsetMax = new Vector2(0f, height * 0.5f);
            return rect;
        }

        private static Color Fade(Color c, float alpha) { c.a = alpha; return c; }

        private Text Label(Transform parent, Font font, int size, TextAnchor side)
        {
            var text = Stretch(parent, "Label").gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = side;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static Text Place(Text text, float left, float top, float width, float height)
        {
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left + width * 0.5f, -top - height * 0.5f);
            return text;
        }

        /// <summary>Heavy narrow lettering for numbers, headers and buttons.</summary>
        private Text Big(Transform parent, int size, float left, float top, float width, float height, TextAnchor side = TextAnchor.MiddleCenter)
        {
            return Place(Label(parent, _storm, size, side), left, top, width, height);
        }

        /// <summary>Plain lettering for everything that is read rather than seen.</summary>
        private Text Small(Transform parent, int size, float left, float top, float width, float height, TextAnchor side = TextAnchor.MiddleCenter)
        {
            return Place(Label(parent, _plain, size, side), left, top, width, height);
        }

        private static void Tone(Text text, Color top, Color bottom)
        {
            var tone = text.gameObject.AddComponent<TwoTone>();
            tone.Letters = true;
            tone.Top = top;
            tone.Bottom = bottom;
        }

        private static Image Shade(Image image, Color top, Color bottom)
        {
            var tone = image.gameObject.AddComponent<TwoTone>();
            tone.Top = top;
            tone.Bottom = bottom;
            return image;
        }

        private static void Rim(Graphic what, float by)
        {
            var outline = what.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.012f, 0.025f, 0.05f, 0.95f);
            outline.effectDistance = new Vector2(by, by);
        }

        /// <summary>A dark outline and a crisp drop shadow, so words stand out on any background, lightning included.</summary>
        private static void Heavy(Text text, float by)
        {
            Rim(text, by);
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.005f, 0.012f, 0.03f, 0.85f);
            shadow.effectDistance = new Vector2(0f, -by * 1.9f);
        }

        /// <summary>One layer of a panel, over all of it and "wider" beyond.</summary>
        private static Image Layer(RectTransform area, Sprite sprite, float wider, Color color)
        {
            RectTransform rect = Stretch(area, "Layer");
            Pin(rect, Vector2.zero, Vector2.one, wider, wider);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image Picture(Transform parent, Sprite sprite, float left, float top, float width, float height, Color color)
        {
            var image = Box(parent, "Picture", left, top, width, height).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// A card of storm glass: a soft glow around it, dark slate that is lighter at the top, mist inside it, and a
        /// thin bright edge. All of it is made once, so nothing has to be blurred while the game runs.
        /// </summary>
        private RectTransform Glass(Transform parent, float left, float top, float width, float height, float solid, Color upper, Color lower, float light = 1f)
        {
            RectTransform area = Box(parent, "Glass", left, top, width, height);
            Shade(Layer(area, _art.Card.Glow, _art.Card.Spill, Color.white), Fade(upper, 0.24f * light), Fade(lower, 0.24f * light));
            Shade(Layer(area, _art.Card.Fill, 0f, Color.white), Fade(GlassTop, Mathf.Min(0.97f, GlassTop.a * solid)), Fade(GlassLow, Mathf.Min(0.97f, GlassLow.a * solid)));
            Layer(area, _art.Mist, -6f, new Color(0.56f, 0.74f, 0.95f, 0.24f));
            Shade(Layer(area, _art.Card.Line, 0f, Color.white), Fade(Color.Lerp(upper, Color.white, 0.25f), Mathf.Lerp(0.55f, 0.95f, light)), Fade(lower, Mathf.Lerp(0.25f, 0.65f, light)));
            return area;
        }

        /// <summary>The see-through body and thin edge of a button.</summary>
        private void Pane(RectTransform area, float solid)
        {
            Shade(Layer(area, _art.Button.Fill, 0f, Color.white), new Color(0.17f, 0.27f, 0.39f, solid), new Color(0.06f, 0.10f, 0.165f, solid));
            Shade(Layer(area, _art.Button.Line, 0f, Color.white), new Color(0.72f, 0.92f, 1f, 0.90f), Fade(Cyan, 0.42f));
        }

        private RectTransform Button(Transform parent, string words, float left, float top, float width, float height, out Text label)
        {
            RectTransform area = Box(parent, words, left, top, width, height);
            Pane(area, 0.74f);
            label = Label(area, _storm, 46, TextAnchor.MiddleCenter);
            label.text = words.ToUpperInvariant();
            label.color = Pale;
            return area;
        }

        /// <summary>The bright call to run, with its own light around it.</summary>
        private Call Calling(Transform parent, string words, float left, float top, float width)
        {
            var call = new Call { Area = Box(parent, words, left, top, width, CallHigh) };
            call.Glow = Layer(call.Area, _art.Button.Glow, _art.Button.Spill, Cyan).canvasRenderer;
            Shade(Layer(call.Area, _art.Button.Fill, 0f, Color.white), new Color(0.74f, 0.97f, 1f), new Color(0.13f, 0.60f, 0.96f));
            Layer(call.Area, _art.Button.Line, 0f, new Color(0.93f, 1f, 1f, 0.95f));
            Text label = Label(call.Area, _storm, 78, TextAnchor.MiddleCenter);
            label.text = words.ToUpperInvariant();
            label.color = Ink;
            return call;
        }

        private void Heading(Transform parent, string words, float top)
        {
            Text text = Big(parent, 104, 0f, top, Wide - 2f * Edge, 104f);
            text.text = words.ToUpperInvariant();
            Tone(text, Color.white, Ice);
        }

        /// <summary>The four moves, small and quiet, for whoever forgot one. The lesson and Settings teach them properly.</summary>
        private void Moves(Transform parent, float top)
        {
            string[] words = { "Turn", "Jump", "Slide", "Full bolt: glide" };
            const float apart = 14f;
            RectTransform row = Box(parent, "Moves", 0f, top, Wide, 52f);
            float left = 0f;
            for (int i = 0; i < words.Length; i++)
            {
                RectTransform chip = Box(row, words[i], left, 0f, 10f, 52f);
                Layer(chip, _art.Pill.Fill, 0f, new Color(0.035f, 0.06f, 0.10f, 0.78f));
                int icons = i == 0 ? 2 : 1;
                for (int k = 0; k < icons; k++)
                {
                    Image icon = Picture(chip, i == 3 ? _art.Bolt : _art.Arrow, 18f + k * 32f, 12f, 28f, 28f, i == 3 ? Gold : Cyan);
                    icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 90f - 180f * k : i == 2 ? 180f : 0f);
                }
                float from = 18f + icons * 32f + 4f;
                Text label = Small(chip, 28, from, 0f, 400f, 52f, TextAnchor.MiddleLeft);
                label.text = words[i];
                label.color = new Color(0.78f, 0.86f, 0.94f);
                float wide = from + Mathf.Ceil(label.preferredWidth) + 20f;
                Place(label, from, 0f, wide - from, 52f);
                chip.sizeDelta = new Vector2(wide, 52f);
                chip.anchoredPosition = new Vector2(left + wide * 0.5f, -26f);
                left += wide + apart;
            }
            row.anchoredPosition += new Vector2((Wide - left + apart) * 0.5f, 0f);
        }

        private GoalRow[] GoalRows(Transform parent, float left, float top, float width)
        {
            var rows = new GoalRow[Goals.Shown];
            for (int i = 0; i < rows.Length; i++)
            {
                RectTransform area = Box(parent, "Goal", left, top + i * 67f, width, 66f);
                Text words = Small(area, 36, 0f, 2f, width - 160f, 50f, TextAnchor.MiddleLeft), tally = Small(area, 34, width - 260f, 2f, 260f, 50f, TextAnchor.MiddleRight);
                tally.color = Quiet;
                RectTransform track = Box(area, "Track", 0f, 53f, width, 6f);
                Layer(track, _art.Hair, 0f, new Color(1f, 1f, 1f, 0.12f));
                rows[i].Fill = Filling(track, _art.Hair, Cyan);
                rows[i].Color = rows[i].Fill.GetComponent<Image>();
                rows[i].Words = words;
                rows[i].Tally = tally;
                rows[i].Tick = Picture(area, _art.Tick, width - 44f, 5f, 42f, 42f, Gold);
            }
            return rows;
        }

        private Swatch MakeSwatch(int kind, int number, float left, float top)
        {
            var s = new Swatch();
            Looks.Look look = Looks.Get(kind, number);
            s.Area = Box(_stashPanel, "Swatch", left, top, 124f, 98f);
            Image glow = Layer(s.Area, _art.Button.Glow, _art.Button.Spill, Fade(Gold, 0.75f));
            s.Chosen = glow.gameObject;
            s.Main = Layer(s.Area, _art.Button.Fill, 0f, look.Main);
            if (kind == Looks.Bolt)
            {
                // A little bolt on its own light.
                s.Main.color = Color.Lerp(look.Main, Color.black, 0.35f);
                s.Second = Picture(s.Area, _art.Bolt, 27f, 14f, 70f, 70f, Color.Lerp(look.Second, Color.white, 0.55f));
            }
            else
            {
                s.Second = Layer(s.Area, _art.Button.Fill, 0f, look.Second);
                s.Second.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            }
            Shade(Layer(s.Area, _art.Button.Line, 0f, Color.white), new Color(0.75f, 0.92f, 1f, 0.55f), Fade(Cyan, 0.22f));
            Image ring = Layer(s.Area, _art.Button.Line, 3f, Gold);
            ring.transform.SetParent(s.Chosen.transform, true);
            s.Lock = Label(s.Area, _storm, 48, TextAnchor.MiddleCenter);
            s.Lock.color = Pale;
            Heavy(s.Lock, 3f);
            return s;
        }

        private void Choice(Transform parent, string words, float top, Func<bool> get, Action<bool> set)
        {
            const float width = Wide - 2f * Edge - 80f;
            RectTransform area = Box(parent, words, 40f, top, width, 98f);
            Layer(area, _art.Button.Fill, 0f, new Color(0.62f, 0.80f, 1f, 0.075f));
            Text label = Small(area, 42, 32f, 0f, 560f, 98f, TextAnchor.MiddleLeft);
            label.text = words;
            label.color = Pale;
            RectTransform plate = Box(area, "State", width - 176f, 14f, 160f, 70f);
            Image back = Layer(plate, _art.Button.Fill, 0f, Color.white);
            Shade(back, Color.white, new Color(0.62f, 0.80f, 0.94f));
            Text state = Label(plate, _storm, 44, TextAnchor.MiddleCenter);
            _rows.Add(new Row { Area = area, State = state, Back = back, Get = get, Set = set });
        }

        /// <summary>A bar with a picture in front of it.</summary>
        private Gauge Bar(Sprite icon, float left, float top, float width, float height, float large, Color color, HudArt.Slab slab)
        {
            RectTransform row = Box(_middle, "Bar", left, top, width, height);
            var bar = new Gauge { Whole = row.gameObject };
            bar.Glow = Layer(row, slab.Glow, slab.Spill, Color.white);
            bar.Glow.gameObject.SetActive(false);
            Layer(row, slab.Fill, 0f, new Color(0.02f, 0.035f, 0.06f, 0.80f));
            bar.Track = Stretch(row, "Track");
            Pin(bar.Track, Vector2.zero, Vector2.one, -4.5f, -4.5f);
            bar.Fill = Filling(bar.Track, slab.Fill, color, Color.white, new Color(0.55f, 0.76f, 0.92f));
            Shade(Layer(row, slab.Line, 0f, Color.white), new Color(0.80f, 0.93f, 1f, 0.85f), Fade(color, 0.55f));
            Image picture = Picture(row, icon, -large * 0.5f - 22f, height * 0.5f - large * 0.5f, large, large, color);
            Rim(picture, 4f);
            bar.Icon = picture.rectTransform;
            return bar;
        }

        private static RectTransform Filling(Transform track, Sprite sprite, Color color) { return Layer((RectTransform)track, sprite, 0f, color).rectTransform; }

        private static RectTransform Filling(Transform track, Sprite sprite, Color color, Color top, Color bottom)
        {
            return Shade(Layer((RectTransform)track, sprite, 0f, color), top, bottom).rectTransform;
        }

        /// <summary>
        /// The storm warning: the cloud's violet on near black, never the yellow, blue or red of a danger on the road.
        /// It stands in the sky, above the road, with a thread of light running out to both sides.
        /// </summary>
        private RectTransform Warning(out CanvasGroup fade, out CanvasRenderer glow, out Text words)
        {
            RectTransform whole = Box(_middle, "Storm warning", 0f, 272f, Wide, 124f);
            fade = whole.gameObject.AddComponent<CanvasGroup>();
            Picture(whole, _art.Fade, -40f, 59f, Wide + 80f, 6f, Violet);
            RectTransform plate = Box(whole, "Plate", 70f, 0f, Wide - 140f, 124f);
            glow = Layer(plate, _art.Button.Glow, _art.Button.Spill, Violet).canvasRenderer;
            Shade(Layer(plate, _art.Button.Fill, 0f, Color.white), new Color(0.15f, 0.11f, 0.27f, 0.95f), new Color(0.035f, 0.03f, 0.075f, 0.95f));
            Shade(Layer(plate, _art.Button.Line, 0f, Color.white), new Color(0.88f, 0.80f, 1f), Violet);
            Picture(plate, _art.Storm, 28f, 17f, 90f, 90f, Violet);
            Picture(plate, _art.Storm, Wide - 140f - 118f, 17f, 90f, 90f, Violet);
            Text kind = Small(plate, 26, 130f, 13f, Wide - 400f, 34f);
            kind.text = "STORM WARNING";
            kind.color = new Color(0.84f, 0.76f, 1f);
            words = Big(plate, 72, 130f, 44f, Wide - 400f, 70f);
            Tone(words, Color.white, new Color(0.88f, 0.82f, 1f));
            whole.gameObject.SetActive(false);
            return whole;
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
            if (BoardOpen || AccountOpen) { _boardCard.gameObject.SetActive(false); _accountCard.gameObject.SetActive(false); Phone.AppleButton(UnityEngine.Rect.zero); }
            _pauseButton.gameObject.SetActive(card == null);
            _skipButton.gameObject.SetActive(card == null && _lesson);
            _hint.gameObject.SetActive(card == null && _hinting);
            if (card != null) { _banner.gameObject.SetActive(false); _bannerLeft = 0f; Calm(); }
            _count.text = "";
            _score.enabled = _metres.enabled = card == null || card == _pauseCard;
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
            _timeLeft = left;
            _week.text = (best > 0 ? "This week's best " + best + " m" : "This week's course") + "  \u2022  <color=#FFCC5C>New course in " + left + "</color>";
            _weekPill.sizeDelta = new Vector2(Mathf.Min(_week.preferredWidth + 64f, Wide - 2f * Edge), _weekPill.sizeDelta.y);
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
            Calm();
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
                    rows[i].Color.color = done ? Gold : Cyan;
                }
        }

        /// <summary>Says for a moment that a goal has been reached.</summary>
        public void Banner(string words)
        {
            _bannerWords.text = words;
            if (_bannerLeft <= 0f) Drop(_banner, _warningLeft > 0f ? SecondLine : FirstLine);
            _bannerLeft = 2.4f;
            _banner.gameObject.SetActive(_card == null);
        }

        /// <summary>The cloud is about to attack: a banner that slides in under the bars and leaves by itself.</summary>
        public void Warn(string words)
        {
            words = words.ToUpperInvariant();
            if (_warningWords.text != words) _warningWords.text = words;
            _warningLeft = WarningLasts;
            _warning.gameObject.SetActive(_card == null);
            Pop("", 0f);
            Animate(0f);
        }

        private const float WarningLasts = 1.8f;
        private const float FirstLine = 404f, SecondLine = 508f;        // where words go that find the storm warning, or each other, in their place

        /// <summary>Moves something to this far below the top.</summary>
        private static void Drop(RectTransform what, float top) { what.anchoredPosition = new Vector2(what.anchoredPosition.x, -top - what.sizeDelta.y * 0.5f); }

        /// <summary>Takes the storm warning away.</summary>
        private void Calm() { _warningLeft = 0f; _warning.gameObject.SetActive(false); }

        /// <summary>The lesson's advice, with an arrow that shows the swipe. No words = no advice.</summary>
        public void Hint(string words, string why, Vector2 way)
        {
            bool show = words != null;
            if (show && _hintShown != words) { _hintShown = words; _hintWords.text = words.ToUpperInvariant(); }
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
                    s.Chosen.SetActive(Looks.Chosen(kind) == i);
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
            // Between two swatches nothing happens; Close, or anywhere outside the card, closes it.
            if (On(_stashPanel, at, 0f) && !On(_stashClose, at)) return true;
            _stashCard.gameObject.SetActive(false);
            _titleCard.gameObject.SetActive(true);
            _closedAt = Time.unscaledTime;
            if (Dressed != null) Dressed(-1);
            if (Changed != null) Changed();
            return true;
        }

        public void ShowPause() { Show(_pauseCard); }

        /// <summary>The end card. "Says" is the cloud's last word, or, with "gift", what is new in the stash.</summary>
        public void ShowEnd(int score, string reason, string who, string says, bool gift, string best, bool record, string other, int toBeat)
        {
            Show(_endCard);
            _endTitle.text = reason;
            _endSwitchWords.text = other.ToUpperInvariant();
            _endScore.text = score + "<size=104> m</size>";
            _endWho.text = who.ToUpperInvariant();
            _endSays.text = says;
            _endWho.color = _endLine.color = _endTail.color = gift ? Gold : Violet;
            _endIcon.sprite = gift ? _art.Bolt : _art.Cloud;
            _endIcon.color = gift ? Gold : new Color(0.46f, 0.39f, 0.74f);
            _endEyes.SetActive(!gift);
            _endBest.text = best;
            _endBest.color = record ? Gold : Color.white;
            _soClose.gameObject.SetActive(toBeat > 0);
            // Without the bar the words above it move into its room.
            float down = toBeat > 0 ? 0f : -20f;
            _endTitle.rectTransform.anchoredPosition = new Vector2(_endTitle.rectTransform.anchoredPosition.x, -60f + down);
            _endScore.rectTransform.anchoredPosition = new Vector2(_endScore.rectTransform.anchoredPosition.x, -176f + down);
            _endBest.rectTransform.anchoredPosition = new Vector2(_endBest.rectTransform.anchoredPosition.x, -299f + down);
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
                row.State.text = on ? "ON" : "OFF";
                row.State.color = on ? Ink : Quiet;
                row.Back.color = on ? new Color(0.45f, 0.90f, 1f) : new Color(0.16f, 0.22f, 0.30f);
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
            if (BoardOpen || AccountOpen) return TapBoard(at);
            // The second half of a double tap on Close must not start a run.
            if (Time.unscaledTime - _closedAt < 0.35f) return true;
            if (On(_titleSwitch, at) || On(_endSwitch, at)) { Switched(); return true; }
            if (On(_pauseButton, at)) { Paused(); return true; }
            if (On(_skipButton, at)) { Skipped(); return true; }
            if (On(_endHome, at) || On(_pauseHome, at)) { _closedAt = Time.unscaledTime; if (Changed != null) Changed(); GoneHome(); return true; }
            if (On(_titleRanks, at) || On(_endRanks, at)) { OpenBoard(); if (Changed != null) Changed(); return true; }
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
        /// <summary>For the PC check: two buttons on show whose tap areas, with the room added for thumbs, share a spot. Or nothing.</summary>
        public string Crowded()
        {
            var shown = new List<RectTransform> { _titleSwitch, _titleStash, _titleSettings, _endSwitch, _endHome, _endSettings, _pauseHome, _pauseSettings, _pauseButton, _skipButton, _lessonButton, _stashClose };
            foreach (Row row in _rows) shown.Add(row.Area);
            foreach (Swatch s in _swatches) shown.Add(s.Area);
            if (_online != null) shown.AddRange(new[] { _titleRanks, _endRanks, _boardSign, _boardName, _boardBad, _boardCheat, _boardBefore, _boardNext, _boardAccount, _boardClose, _accountRename, _accountOut, _accountDelete, _accountClose });
            shown.RemoveAll(b => b == null || !b.gameObject.activeInHierarchy);
            float unit = _safe.lossyScale.x;
            foreach (RectTransform a in shown)
                foreach (RectTransform b in shown)
                {
                    if (a == b) continue;
                    Vector2 middle = Centre(b), half = b.rect.size * (0.5f * unit);
                    for (float x = -1f; x <= 1f; x += 0.1f)
                        for (float y = -1f; y <= 1f; y += 0.1f)
                        {
                            // Just inside the edge that the thumb's room gives b.
                            float wide = half.x + (b.name == "Swatch" ? 5.5f : 6.5f) * unit, high = half.y + (y < 0f ? b.name == "Swatch" ? 5.5f : 13.5f : 5.5f) * unit;
                            if (On(a, middle + new Vector2(x * wide, y * high), a.name == "Swatch" ? 6f : 24f)) return a.name + " and " + b.name;
                        }
                }
            return null;
        }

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
                case "close": button = _stashClose; break;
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
            if (area == null || !area.gameObject.activeInHierarchy) return false;
            // A little larger than it looks, for thumbs.
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, at, null, out local);
            Rect r = area.rect;
            return local.x > r.xMin - Mathf.Min(spare, 7f) && local.x < r.xMax + Mathf.Min(spare, 7f) && local.y > r.yMin - Mathf.Min(spare, 14f) && local.y < r.yMax + Mathf.Min(spare, 6f);
        }

        /// <summary>The distance. Every figure is equally wide, so nothing jitters while it counts.</summary>
        public void Score(int metres)
        {
            if (metres == _shownScore) return;
            _shownScore = metres;
            string words = metres.ToString();
            _score.text = words;
            if (words.Length == _digits) return;
            _digits = words.Length;
            const float gap = 16f;
            float unit = _metres.preferredWidth, right = Wide * 0.5f + (_digits * _digit + gap + unit) * 0.5f - gap - unit;
            _score.rectTransform.anchoredPosition = new Vector2(right - 400f, _score.rectTransform.anchoredPosition.y);
            _metres.rectTransform.anchoredPosition = new Vector2(right + gap + 50f, _metres.rectTransform.anchoredPosition.y);
        }

        /// <summary>Bolt charge: 1 = full, up to 2 when held on to. Below 0 hides the bar.</summary>
        public void Charge(float amount)
        {
            if (_charge.Whole.activeSelf != amount >= 0f) _charge.Whole.SetActive(amount >= 0f);
            _amount = amount;
            if (amount < 0f) RingWorth(0);
            Fill(_charge.Fill, amount);
            Fill(_extraFill, amount - 1f);
            _chargeColor.color = Color.Lerp(new Color(0.20f, 0.52f, 1f), new Color(0.70f, 0.95f, 1f), amount);
            Glow();
        }

        /// <summary>Shows how many times the usual metres the rings pay. 0 hides it.</summary>
        public void RingWorth(int times)
        {
            if (times == _worthShown) return;
            _worthShown = times;
            _worthBadge.gameObject.SetActive(times > 0);
            _worth.text = times <= 0 ? "" : times == 1 ? "x1" : times == 2 ? "x2" : "x3";
            Glow();
        }

        /// <summary>The electric state of the bar and its badge: 0 = still filling, 1 = full, 2 = the rings pay more, in gold.</summary>
        private void Glow()
        {
            int state = _amount < 1f ? 0 : _worthShown >= 2 ? 2 : 1;
            int key = state * 4 + Mathf.Max(_worthShown, 0);
            if (key == _glowing) return;
            _glowing = key;
            Color badge = _worthShown >= 2 ? Gold : Cyan;
            _charge.Glow.gameObject.SetActive(state > 0);
            _charge.Glow.color = state == 2 ? Gold : Cyan;
            _arc.gameObject.SetActive(state > 0);
            _worthLine.color = badge;
            _worth.color = Color.Lerp(badge, Color.white, 0.35f);
            _worthGlow.GetComponent<Image>().color = badge;
        }

        private static void Fill(RectTransform fill, float amount)
        {
            fill.gameObject.SetActive(amount > 0.01f);
            fill.anchorMax = new Vector2(Mathf.Clamp(amount, 0.06f, 1f), 1f);
        }

        public void Danger(float left)
        {
            bool show = left > 0f;
            if (_danger.Whole.activeSelf != show) _danger.Whole.SetActive(show);
            if (show) Fill(_danger.Fill, left);
        }

        /// <summary>A short word of praise or advice that fades by itself.</summary>
        public void Pop(string text, float seconds)
        {
            // Capitals, except for a plain "+50 m".
            _pop.text = text.Length > 0 && text[0] == '+' ? text : text.ToUpperInvariant();
            _popFits = text.Length == 0 ? 2f : 0.97f * _pop.rectTransform.rect.width / _pop.preferredWidth;     // long words must not bounce off the screen
            // As high in the sky as there is room, so the road stays in view.
            bool warned = _warningLeft > 0f, taken = warned && _bannerLeft > 0f && _banner.anchoredPosition.y > -FirstLine - 60f;
            Drop(_pop.rectTransform, !warned ? 292f : taken ? SecondLine : FirstLine);
            _popLeft = _popFor = seconds;
            Animate(0f);
        }

        public bool Popping { get { return _popLeft > 0f; } }

        public void Animate(float dt)
        {
            _time += dt;
            WatchBoard();
            // All light here swells and fades about once a second, and stays still with Reduced motion.
            bool calm = Choices.Calm;
            float swell = calm ? 0.7f : 0.5f + 0.5f * Mathf.Sin(_time * 5.4f);
            for (int i = 0; i < _calls.Length; i++)
            {
                if (!_calls[i].Area.gameObject.activeInHierarchy) continue;
                _calls[i].Glow.SetAlpha(0.45f + 0.55f * swell);
                _calls[i].Area.localScale = Vector3.one * (calm ? 1f : 1f + 0.014f * swell);
            }
            // The full bolt throbs, its bar glows, and a thread of lightning lies along it.
            bool full = _amount >= 1f;
            _charge.Icon.localScale = Vector3.one * (full ? 1.2f + (calm ? 0f : 0.08f * swell) : 1f);
            if (full)
            {
                _charge.Glow.canvasRenderer.SetAlpha(0.6f + 0.4f * swell);
                float beat = _time * 2.2f;
                _arcLight.SetAlpha(calm ? 0.75f : 0.95f * Mathf.Sin((beat - Mathf.Floor(beat)) * Mathf.PI));
                _arc.localScale = new Vector3(1f, calm || ((int)beat & 1) == 0 ? 1f : -1f, 1f);
            }
            if (_worthShown > 0) _worthGlow.SetAlpha(!full && _worthShown < 2 ? 0.25f : 0.55f + 0.45f * swell);
            if (_warningLeft > 0f)
            {
                _warningLeft -= dt;
                float since = WarningLasts - _warningLeft, come = Mathf.Clamp01(since / 0.22f), go = Mathf.Clamp01(_warningLeft / 0.25f);
                come = 1f - (1f - come) * (1f - come);
                _warningFade.alpha = Mathf.Min(come, go);
                _warning.anchoredPosition = new Vector2(500f - (calm ? 0f : 160f * (1f - come)), _warning.anchoredPosition.y);
                _warningGlow.SetAlpha(calm ? 0.8f : 0.7f + 0.3f * Mathf.Cos(since * 9f));
                if (_warningLeft <= 0f) _warning.gameObject.SetActive(false);
            }

            if (_hinting && _hint.gameObject.activeSelf)
            {
                // The arrow travels the way the finger should, then starts again.
                float t = Choices.Calm ? 0.5f : Mathf.Repeat(_time * 1.05f, 1f), ease = 1f - (1f - t) * (1f - t);
                _arrow.anchoredPosition = _arrowWay * ((ease - 0.5f) * 260f);
                _arrow.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(_arrowWay.x, _arrowWay.y) * Mathf.Rad2Deg);
                _arrowColor.color = new Color(1f, 0.86f, 0.46f, _arrowWay == Vector2.zero ? 0f : Choices.Calm ? 1f : Mathf.Clamp01(Mathf.Min(t * 6f, (1f - t) * 4f)));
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
