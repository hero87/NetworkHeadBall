using HeadBall.Audio;
using HeadBall.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeadBall.Editor
{
    /// <summary>Small vocabulary for laying out the interface. Positions are offsets from the given anchor at 1920x1080.</summary>
    internal sealed class UiFactory
    {
        private readonly TMP_FontAsset _font;
        private readonly Material _headline;
        private readonly AudioDirector _audio;

        public UiFactory(AudioDirector audio)
        {
            _audio = audio;
            _font = ContentPaths.Load<TMP_FontAsset>(ArtPreparation.FontAsset);
            _headline = ContentPaths.Load<Material>(ArtPreparation.OutlineMaterial);
        }

        public static Sprite UiSprite(string name) => ContentPaths.Sprite("UI.png", name);

        public RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = LayerMask.NameToLayer("UI");
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public RectTransform Stretch(Transform parent, string name)
        {
            RectTransform rect = Node(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            return rect;
        }

        /// <summary>A full-screen group with its own canvas, so changes in one screen never rebuild another.</summary>
        public UiPanel Screen(Transform parent, string name, bool visibleAtStart, float hiddenScale)
        {
            RectTransform rect = Stretch(parent, name);
            rect.gameObject.AddComponent<Canvas>();
            rect.gameObject.AddComponent<GraphicRaycaster>();
            rect.gameObject.AddComponent<CanvasGroup>();
            var panel = rect.gameObject.AddComponent<UiPanel>();
            panel.Set("_visibleAtStart", visibleAtStart).Set("_hiddenScale", hiddenScale);
            return panel;
        }

        public Image Image(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var image = Node(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.type = sprite != null && sprite.border != Vector4.zero ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            return image;
        }

        public TextMeshProUGUI Text(Transform parent, string name, string content, float fontSize, Color color, Vector2 anchor, Vector2 position, Vector2 size, bool headline = true)
        {
            var text = Node(parent, name, anchor, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = _font;
            if (headline) text.fontSharedMaterial = _headline;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.characterSpacing = 2f;
            return text;
        }

        public Button Button(Transform parent, string name, string sprite, string label, float fontSize, Vector2 anchor, Vector2 position, Vector2 size, out TextMeshProUGUI labelText)
        {
            Image image = Image(parent, name, UiSprite(sprite), anchor, position, size);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.93f, 0.97f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.86f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.65f, 0.75f);
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            // Movement keys and space must never select or press a button during a match.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var feedback = image.gameObject.AddComponent<PressFeedback>();
            feedback.Set("_audio", _audio).Set("_selectable", button);
            labelText = Text(image.transform, "Label", label, fontSize, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), size);
            return button;
        }

        public TMP_InputField InputField(Transform parent, string name, string placeholder, Vector2 anchor, Vector2 position, Vector2 size, int limit, TMP_InputField.ContentType type)
        {
            Image background = Image(parent, name, ContentPaths.Sprite(ArtPreparation.RoundedBox), anchor, position, size);
            background.color = new Color(0.03f, 0.08f, 0.17f, 0.95f);
            background.raycastTarget = true;
            background.pixelsPerUnitMultiplier = 1.4f;

            RectTransform viewport = Stretch(background.transform, "Text Area");
            viewport.offsetMin = new Vector2(22f, 6f);
            viewport.offsetMax = new Vector2(-22f, -6f);
            viewport.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI hint = StretchedText(viewport, "Placeholder", placeholder, new Color(1f, 1f, 1f, 0.35f));
            TextMeshProUGUI value = StretchedText(viewport, "Text", string.Empty, Color.white);

            var field = background.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = viewport;
            field.textComponent = value;
            field.placeholder = hint;
            field.fontAsset = _font;
            field.pointSize = 40f;
            field.contentType = type;
            field.characterLimit = limit;
            field.caretColor = new Color(1f, 0.82f, 0.25f);
            field.customCaretColor = true;
            field.caretWidth = 3;
            field.selectionColor = new Color(0.2f, 0.55f, 1f, 0.6f);
            field.targetGraphic = background;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }

        private TextMeshProUGUI StretchedText(Transform parent, string name, string content, Color color)
        {
            TextMeshProUGUI text = Text(parent, name, content, 40f, color, Vector2.zero, Vector2.zero, Vector2.zero, headline: false);
            text.rectTransform.anchorMax = Vector2.one;
            return text;
        }
    }
}
