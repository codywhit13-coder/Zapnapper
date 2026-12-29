using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>Score, messages, the bolt and "cloud is close" bars, and a small test readout.</summary>
    public sealed class Hud
    {
        private readonly RectTransform _safe;
        private readonly Text _score;
        private readonly Text _title;
        private readonly Text _message;
        private readonly Text _readout;
        private readonly RectTransform _panel;
        private readonly GameObject _danger;
        private readonly RectTransform _dangerFill;
        private Rect _lastSafeArea;
        private int _shownScore = -1;
        private readonly Text _pop;
        private readonly GameObject _charge;
        private readonly RectTransform _chargeFill;
        private readonly Image _chargeColor;
        private float _popLeft;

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

            _safe = Rect(go.transform, "Safe area", Vector2.zero, Vector2.one);
            // Darkens the scene behind messages, or white words get lost on the cloud and arrows.
            RectTransform panel = Rect(_safe, "Panel", new Vector2(0.03f, 0.36f), new Vector2(0.97f, 0.83f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.05f, 0.16f, 0.72f);
            _panel = panel;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _score = Label(font, 96, new Vector2(0f, 0.88f), new Vector2(1f, 1f));
            _title = Label(font, 120, new Vector2(0f, 0.68f), new Vector2(1f, 0.82f));
            _message = Label(font, 54, new Vector2(0.05f, 0.365f), new Vector2(0.95f, 0.67f));
            _readout = Label(font, 34, new Vector2(0f, 0f), new Vector2(1f, 0.035f));

            _pop = Label(font, 64, new Vector2(0f, 0.755f), new Vector2(1f, 0.825f));
            _pop.color = Shapes.FullBolt;

            _chargeFill = Bar(font, "Bolt", 0.866f, out _charge);
            _chargeColor = _chargeFill.GetComponent<Image>();
            _dangerFill = Bar(font, "Cloud", 0.836f, out _danger);
            _danger.SetActive(false);
        }

        /// <summary>A named bar. Returns the part that fills up.</summary>
        private RectTransform Bar(Font font, string name, float bottom, out GameObject whole)
        {
            RectTransform row = Rect(_safe, name, new Vector2(0f, bottom), new Vector2(1f, bottom + 0.02f));
            RectTransform back = Rect(row, "Back", new Vector2(0.27f, 0f), new Vector2(0.77f, 1f));
            back.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            RectTransform fill = Rect(back, "Fill", Vector2.zero, Vector2.one);
            fill.gameObject.AddComponent<Image>().color = Shapes.Cloud;
            Text label = Label(font, 34, Vector2.zero, Vector2.one);
            label.rectTransform.SetParent(row, false);
            label.rectTransform.anchorMin = new Vector2(0f, -0.5f);
            label.rectTransform.anchorMax = new Vector2(0.25f, 1.5f);
            label.alignment = TextAnchor.MiddleRight;
            label.text = name;
            whole = row.gameObject;
            return fill;
        }

        /// <summary>Bolt charge from 0 to 1. Below 0 hides the bar.</summary>
        public void Charge(float amount)
        {
            if (_charge.activeSelf != amount >= 0f) _charge.SetActive(amount >= 0f);
            _chargeFill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
            _chargeColor.color = Color.Lerp(Shapes.Bolt, Shapes.FullBolt, amount);
        }

        /// <summary>A short word of praise or advice that fades by itself.</summary>
        public void Pop(string text, float seconds)
        {
            _pop.text = text;
            _popLeft = seconds;
        }

        public bool Popping { get { return _popLeft > 0f; } }

        public void Animate(float dt)
        {
            if (_popLeft <= 0f) return;
            _popLeft -= dt;
            Color c = _pop.color;
            c.a = Mathf.Clamp01(_popLeft / 0.25f);
            _pop.color = c;
            if (_popLeft <= 0f) _pop.text = "";
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            var rect = go.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Text Label(Font font, int size, Vector2 min, Vector2 max)
        {
            var text = Rect(_safe, "Label", min, max).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(3f, -3f);
            return text;
        }

        /// <summary>Keeps everything clear of the notch, Dynamic Island and home bar.</summary>
        public void FitScreen(Rect area)
        {
            if (area == _lastSafeArea || Screen.width == 0 || Screen.height == 0) return;
            _lastSafeArea = area;
            _safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            _safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
        }

        public void Score(int metres)
        {
            if (metres == _shownScore) return;
            _shownScore = metres;
            _score.text = metres + " m";
        }

        /// <summary>Shows a panel of words, or hides it if the title is empty. Low leaves the scene above it in view.</summary>
        public void Say(string title, string message, bool showScore, bool low = false)
        {
            _panel.gameObject.SetActive(title.Length > 0);
            Span(_panel, low ? 0.04f : 0.36f, low ? 0.475f : 0.83f);
            Span(_title.rectTransform, low ? 0.345f : 0.68f, low ? 0.465f : 0.82f);
            Span(_message.rectTransform, low ? 0.045f : 0.365f, low ? 0.345f : 0.67f);
            _score.enabled = showScore;
            _title.text = title;
            if (title.Length > 0) Pop("", 0f);
            _message.text = message;
        }

        private static void Span(RectTransform rect, float bottom, float top)
        {
            rect.anchorMin = new Vector2(rect.anchorMin.x, bottom);
            rect.anchorMax = new Vector2(rect.anchorMax.x, top);
        }

        public void Danger(float left)
        {
            bool show = left > 0f;
            if (_danger.activeSelf != show) _danger.SetActive(show);
            if (show) _dangerFill.anchorMax = new Vector2(left, 1f);
        }

        public void Readout(string text) { _readout.text = text; }
    }
}
