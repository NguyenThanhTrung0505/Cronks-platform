using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Cronks.UI
{
    /// <summary>
    /// Helper dựng nhanh thành phần uGUI thống nhất (hỗ trợ tiếng Việt có dấu trên Windows & Android).
    /// </summary>
    public static class CronksUiFactory
    {
        private static Font _cachedFont;

        public static Font GetDefaultFont()
        {
            if (_cachedFont != null) return _cachedFont;

            try
            {
                _cachedFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Roboto" }, 22);
            }
            catch
            {
                _cachedFont = null;
            }

            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return _cachedFont;
        }

        public static RectTransform CreatePanel(string name, Transform parent, Color bgColor, bool blockRaycast = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = blockRaycast;
            return go.GetComponent<RectTransform>();
        }

        public static Text CreateText(
            string name,
            Transform parent,
            string content,
            int fontSize,
            Color color,
            FontStyle style = FontStyle.Normal,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = GetDefaultFont();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.fontStyle = style;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        public static Button CreateButton(
            string name,
            Transform parent,
            string label,
            Color bgColor,
            Color textColor,
            int fontSize,
            float preferredHeight,
            UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            btn.colors = colors;

            if (onClick != null) btn.onClick.AddListener(onClick);

            var le = go.GetComponent<LayoutElement>();
            le.minHeight = preferredHeight;
            le.preferredHeight = preferredHeight;
            le.flexibleWidth = 1f;

            var txt = CreateText("Label", go.transform, label, fontSize, textColor, FontStyle.Bold, TextAnchor.MiddleCenter);
            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 4f);
            rt.offsetMax = new Vector2(-8f, -4f);

            return btn;
        }

        public static void SetButtonLabel(Button btn, string label)
        {
            if (btn == null) return;
            var txt = btn.GetComponentInChildren<Text>();
            if (txt != null) txt.text = label;
        }
    }
}
