using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using WormArena.Core;
using WormArena.Utilities;

namespace WormArena.UI
{
    /// <summary>Runtime uGUI builders (so the whole UI ships as code: no scenes/prefabs to author by hand).</summary>
    public static class UIKit
    {
        static Font font; public static Font Font => font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        public static readonly Color Ink = new Color(.07f, .08f, .20f, .96f), Card = new Color(.16f, .18f, .38f, 1f), Card2 = new Color(.22f, .25f, .50f, 1f),
            Green = new Color(.25f, .80f, .38f), Orange = new Color(1f, .62f, .18f), Pink = new Color(1f, .34f, .52f), Blue = new Color(.28f, .56f, 1f),
            Purple = new Color(.58f, .36f, 1f), Grey = new Color(.38f, .40f, .58f), Gold = new Color(1f, .82f, .25f);

        public static Canvas NewCanvas(string name, int order)
        {
            var go = new GameObject(name); UnityEngine.Object.DontDestroyOnLoad(go);
            var c = go.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
            { var es = new GameObject("EventSystem"); UnityEngine.Object.DontDestroyOnLoad(es); es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>(); }
            return c;
        }

        public static RectTransform Rect(string name, Transform parent)
        { var g = new GameObject(name, typeof(RectTransform)); g.transform.SetParent(parent, false); return (RectTransform)g.transform; }
        public static void Stretch(RectTransform r, float l = 0, float t = 0, float rr = 0, float b = 0)
        { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rr, -t); }
        public static void Anchor(RectTransform r, Vector2 amin, Vector2 amax, Vector2 pivot, Vector2 pos, Vector2 size)
        { r.anchorMin = amin; r.anchorMax = amax; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; }
        public static void Corner(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size) => Anchor(r, anchor, anchor, anchor, pos, size);
        public static LayoutElement Size(GameObject g, float w, float h)
        { var l = g.GetComponent<LayoutElement>() ?? g.AddComponent<LayoutElement>(); if (w > 0) { l.preferredWidth = w; l.minWidth = w; } if (h > 0) { l.preferredHeight = h; l.minHeight = h; } return l; }

        public static Image Panel(Transform p, Color c, string name = "Panel")
        { var r = Rect(name, p); var i = r.gameObject.AddComponent<Image>(); i.sprite = ProceduralArt.Rounded; i.type = Image.Type.Sliced; i.color = c; i.pixelsPerUnitMultiplier = 1f; return i; }

        public static Text Label(Transform p, string text, int size = 32, TextAnchor a = TextAnchor.MiddleCenter, Color? col = null, FontStyle st = FontStyle.Bold)
        {
            var r = Rect("Text", p); var t = r.gameObject.AddComponent<Text>(); t.font = Font; t.text = text; t.fontSize = size; t.alignment = a;
            t.color = col ?? Color.white; t.fontStyle = st; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .35f); sh.effectDistance = new Vector2(1.5f, -2f);
            return t;
        }

        public static Button Btn(Transform p, string text, Color col, UnityAction onClick, float w = 0, float h = 0, int size = 34)
        {
            var img = Panel(p, col, "Btn_" + text); var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.transition = Selectable.Transition.None;
            var lab = Label(img.transform, text, size); Stretch(lab.rectTransform, 8, 4, 8, 4);
            img.gameObject.AddComponent<ButtonFx>().tint = col;
            if (onClick != null) b.onClick.AddListener(onClick);
            Size(img.gameObject, w, h); return b;
        }
        public static void SetText(Button b, string s) { var t = b.GetComponentInChildren<Text>(); if (t != null) t.text = s; }

        public static InputField Input(Transform p, string placeholder, bool password, float w, float h, int size = 32)
        {
            var img = Panel(p, new Color(.08f, .09f, .22f, 1f), "Input"); var f = img.gameObject.AddComponent<InputField>(); f.targetGraphic = img;
            var txt = Label(img.transform, "", size, TextAnchor.MiddleLeft, Color.white, FontStyle.Normal); Stretch(txt.rectTransform, 20, 6, 20, 6); txt.raycastTarget = true;
            var ph = Label(img.transform, placeholder, size, TextAnchor.MiddleLeft, new Color(1, 1, 1, .35f), FontStyle.Italic); Stretch(ph.rectTransform, 20, 6, 20, 6);
            f.textComponent = txt; f.placeholder = ph; if (password) f.contentType = InputField.ContentType.Password;
            Size(img.gameObject, w, h); return f;
        }

        public static VerticalLayoutGroup VBox(Transform p, float spacing = 12, int pad = 0, TextAnchor a = TextAnchor.UpperCenter, string name = "VBox")
        {
            var r = Rect(name, p); var v = r.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad);
            v.childAlignment = a; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false; return v;
        }
        public static HorizontalLayoutGroup HBox(Transform p, float spacing = 12, int pad = 0, TextAnchor a = TextAnchor.MiddleCenter, string name = "HBox")
        {
            var r = Rect(name, p); var v = r.gameObject.AddComponent<HorizontalLayoutGroup>(); v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad);
            v.childAlignment = a; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false; return v;
        }

        /// <summary>Vertical scroll list; returns the content container.</summary>
        public static RectTransform Scroll(Transform p, float spacing = 10)
        {
            var root = Rect("Scroll", p); var sr = root.gameObject.AddComponent<ScrollRect>(); root.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", root); content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(.5f, 1f);
            var v = content.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = spacing; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false; v.padding = new RectOffset(8, 8, 8, 8);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = content; sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 40f;
            Size(root.gameObject, 0, 0); return content;
        }
        public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject); }

        public static Button Toggle(Transform p, string label, bool value, Action<bool> on, float w = 0, float h = 90)
        {
            Button b = null; bool v = value; string Txt() => label + ": " + (v ? "ON" : "OFF");
            b = Btn(p, Txt(), v ? Green : Grey, null, w, h, 32);
            b.onClick.AddListener(() => { v = !v; on(v); SetText(b, Txt()); b.GetComponent<ButtonFx>().tint = v ? Green : Grey; b.GetComponent<Image>().color = v ? Green : Grey; });
            return b;
        }

        public static Slider SliderBar(Transform p, float value, Action<float> on, float w, float h = 50)
        {
            var root = Rect("Slider", p); Size(root.gameObject, w, h);
            var bg = Panel(root, new Color(.08f, .09f, .22f, 1f), "bg"); Anchor(bg.rectTransform, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, 18));
            var fillArea = Rect("FillArea", root); Stretch(fillArea, 10, 0, 10, 0);
            var fill = Panel(fillArea, Green, "Fill"); fill.rectTransform.anchorMin = new Vector2(0, .5f); fill.rectTransform.anchorMax = new Vector2(0, .5f); fill.rectTransform.sizeDelta = new Vector2(10, 18);
            var handleArea = Rect("HandleArea", root); Stretch(handleArea, 14, 0, 14, 0);
            var handle = Panel(handleArea, Color.white, "Handle"); handle.rectTransform.sizeDelta = new Vector2(34, 34);
            var s = root.gameObject.AddComponent<Slider>(); s.fillRect = fill.rectTransform; s.handleRect = handle.rectTransform; s.targetGraphic = handle; s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1; s.value = value; s.onValueChanged.AddListener(v => on(v)); return s;
        }

        /// <summary>Row of circles previewing a skin (pattern, colours, eyes).</summary>
        public static RectTransform SkinPreview(Transform p, SkinDef skin, float size = 46, int count = 9)
        {
            var row = HBox(p, -size * .35f, 0, TextAnchor.MiddleCenter, "SkinPreview");
            for (int i = count - 1; i >= 0; i--)
            {
                var img = Rect("seg", row.transform).gameObject.AddComponent<Image>(); img.sprite = ProceduralArt.Circle; img.color = skin.ColorAt(i, 0f); img.raycastTarget = false;
                Size(img.gameObject, size, size); img.transform.SetSiblingIndex(0);
                if (i == 0)
                {
                    foreach (float dy in new[] { .2f, -.2f })
                    { var e = Rect("eye", img.transform).gameObject.AddComponent<Image>(); e.sprite = ProceduralArt.Eye; e.raycastTarget = false; Anchor(e.rectTransform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(size * .18f, size * dy * 1.6f), Vector2.one * size * .42f); }
                }
            }
            return (RectTransform)row.transform;
        }
        public static Color Hash(string s) { int h = s != null ? s.GetHashCode() : 0; return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, .55f, .9f); }
        public static void Avatar(Transform p, string name, float size)
        {
            var img = Rect("avatar", p).gameObject.AddComponent<Image>(); img.sprite = ProceduralArt.Circle; img.color = Hash(name); Size(img.gameObject, size, size);
            var l = Label(img.transform, string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant(), (int)(size * .5f)); Stretch(l.rectTransform);
        }
    }

    /// <summary>Press-scale animation + click sound for every button.</summary>
    public class ButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler, IPointerEnterHandler
    {
        public Color tint = Color.white; float target = 1f; Vector3 baseScale = Vector3.one;
        void Awake() { baseScale = transform.localScale; }
        void Update() { transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f)); }
        public void OnPointerDown(PointerEventData e) { target = .93f; }
        public void OnPointerUp(PointerEventData e) { target = 1f; }
        public void OnPointerEnter(PointerEventData e) { }
        public void OnPointerClick(PointerEventData e) { AudioManager.I?.Play("click"); }
        void OnDisable() { target = 1f; transform.localScale = baseScale; }
    }
}
