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
        private readonly Sprite _round, _boltIcon, _cloudIcon;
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
        private Rect _lastSafeArea;
        private int _shownScore = -1;
        private RectTransform _card;     // the card on show, or null while running
        private float _closedAt = -10f;
        private float _popLeft, _popFor, _popFits = 2f, _time, _amount;

        /// <summary>Called when the player changes a setting.</summary>
        public Action Changed;

        /// <summary>Called when the player taps the button for the other kind of run.</summary>
        public Action Switched;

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
            Text help = Label(_titleCard, 43, 0.06f, 0.116f, 0.94f, 0.248f);
            help.text = "Swipe left or right to dodge and turn.\nSwipe up to jump, down to slide.\nFull bolt: jump to glide, or wait for more!";
            help.lineSpacing = 1.12f;
            _titleTap = Label(_titleCard, 74, 0f, 0.336f, 1f, 0.4f);
            _titleTap.text = "Tap to run";
            Tone(_titleTap, Color.white, Steel);
            Text words;
            _titleSwitch = Button(_titleCard, "Practice", 0.05f, 0.04f, 0.49f, 0.098f, out words);
            _titleSettings = Button(_titleCard, "Settings", 0.51f, 0.04f, 0.95f, 0.098f, out words);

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
            _endSwitch = Button(_endCard, "Practice", 0.09f, 0.058f, 0.49f, 0.108f, out _endSwitchWords);
            _endSettings = Button(_endCard, "Settings", 0.51f, 0.058f, 0.91f, 0.108f, out words);

            _pauseCard = Rect(_safe, "Pause", Vector2.zero, Vector2.one);
            Panel(_pauseCard, 0.1f, 0.42f, 0.9f, 0.68f, Card);
            Text paused = Label(_pauseCard, 112, 0.1f, 0.58f, 0.9f, 0.67f);
            paused.text = "Paused";
            Tone(paused, Color.white, Steel);
            Label(_pauseCard, 56, 0.1f, 0.51f, 0.9f, 0.58f).text = "Tap to carry on";
            _pauseSettings = Button(_pauseCard, "Settings", 0.3f, 0.44f, 0.7f, 0.495f, out words);

            _settingsCard = Rect(_safe, "Settings", Vector2.zero, Vector2.one);
            Panel(_settingsCard, 0.05f, 0.24f, 0.95f, 0.76f, new Color(0.045f, 0.06f, 0.09f, 0.97f));
            Text heading = Label(_settingsCard, 84, 0.1f, 0.675f, 0.9f, 0.75f);
            heading.text = "Settings";
            Tone(heading, Color.white, Steel);
            Choice("Music", 0.605f, () => Choices.Music, v => Choices.Music = v);
            Choice("Sounds", 0.535f, () => Choices.Sound, v => Choices.Sound = v);
            Choice("Vibration", 0.465f, () => Choices.Vibration, v => Choices.Vibration = v);
            Choice("Reduced motion", 0.395f, () => Choices.Calm, v => Choices.Calm = v);
            Button(_settingsCard, "Close", 0.3f, 0.27f, 0.7f, 0.335f, out words);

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

        public void ShowRun() { Show(null); }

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
                if (_card != null) _card.gameObject.SetActive(true);
                _closedAt = Time.unscaledTime;
                _settingsCard.gameObject.SetActive(false);      // the Close button, or anywhere else
                if (Changed != null) Changed();
                return true;
            }
            // The second half of a double tap on Close must not start a run.
            if (Time.unscaledTime - _closedAt < 0.35f) return true;
            if (On(_titleSwitch, at) || On(_endSwitch, at)) { Switched(); return true; }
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
        /// <summary>For the PC check: taps the middle of the Practice or Weekly course button now on show.</summary>
        public bool PressSwitch()
        {
            RectTransform button = _titleSwitch.gameObject.activeInHierarchy ? _titleSwitch : _endSwitch;
            return Tap(RectTransformUtility.WorldToScreenPoint(null, button.TransformPoint(button.rect.center)));
        }
#endif

        private static bool On(RectTransform area, Vector2 at)
        {
            if (!area.gameObject.activeInHierarchy) return false;
            // A little larger than it looks, for thumbs.
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, at, null, out local);
            Rect r = area.rect;
            return local.x > r.xMin - 24f && local.x < r.xMax + 24f && local.y > r.yMin - 14f && local.y < r.yMax + 6f;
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
