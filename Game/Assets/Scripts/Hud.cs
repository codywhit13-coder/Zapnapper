using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>Score, messages, the "cloud is close" bar and a small test readout.</summary>
    public sealed class Hud
    {
        private readonly RectTransform _safe;
        private readonly Text _score;
        private readonly Text _title;
        private readonly Text _message;
        private readonly Text _readout;
        private readonly GameObject _panel;
        private readonly GameObject _danger;
        private readonly RectTransform _dangerFill;
        private Rect _lastSafeArea;
        private int _shownScore = -1;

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
            RectTransform panel = Rect(_safe, "Panel", new Vector2(0.03f, 0.42f), new Vector2(0.97f, 0.83f));
            panel.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.05f, 0.16f, 0.72f);
            _panel = panel.gameObject;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _score = Label(font, 96, new Vector2(0f, 0.88f), new Vector2(1f, 1f));
            _title = Label(font, 120, new Vector2(0f, 0.66f), new Vector2(1f, 0.82f));
            _message = Label(font, 54, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.66f));
            _readout = Label(font, 34, new Vector2(0f, 0f), new Vector2(1f, 0.035f));

            RectTransform bar = Rect(_safe, "Danger", new Vector2(0.25f, 0.865f), new Vector2(0.75f, 0.885f));
            bar.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            _dangerFill = Rect(bar, "Fill", Vector2.zero, Vector2.one);
            _dangerFill.gameObject.AddComponent<Image>().color = Shapes.Cloud;
            _danger = bar.gameObject;
            _danger.SetActive(false);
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

        public void Say(string title, string message, bool showScore)
        {
            _panel.SetActive(title.Length > 0);
            _score.enabled = showScore;
            _title.text = title;
            _message.text = message;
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
