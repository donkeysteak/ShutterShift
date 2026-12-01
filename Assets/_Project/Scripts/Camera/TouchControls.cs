using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ShutterShift
{
    /// <summary>
    /// Phone / tablet controls (web builds on mobile): tap the screen to raise the camera, swipe the FOCUS and LENS
    /// sliders to turn the two knobs, and press SNAP for the shutter. Cards and lines continue on a tap.
    /// Built at runtime by <see cref="CameraRig"/>, so no scene rebuild is needed. Settings are on the Systems object.
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public enum Mode { Auto, On, Off }

        [Header("Touch settings")]
        [Tooltip("Auto = on for phones/tablets and as soon as the screen is touched. On = always (test with the mouse). Off = never.")]
        public Mode mode = Mode.Auto;
        [Tooltip("How far a swipe turns a knob. 1 = sliding across the whole strip turns the knob about 2/3 of its range.")]
        [Range(0.3f, 3f)] public float sensitivity = 1f;
        [Min(120f)] public float sliderWidth = 600f;
        [Min(80f)] public float sliderHeight = 150f;
        [Min(100f)] public float shutterSize = 270f;
        [Tooltip("On touch, the camera's own shutter button can be tapped too; it glows so it's easy to find.")]
        public bool tapCameraShutter = true;
        [Tooltip("How much bigger than the drawn button its tap area is.")]
        [Range(1f, 3f)] public float shutterHitScale = 1.8f;
        [Range(0.2f, 1f)] public float opacity = 0.8f;
        [Tooltip("Small button in the top-right corner that lets players switch touch Auto / On / Off. Their choice is remembered.")]
        public bool showToggle = false;

        /// <summary>True while touch controls are in use (prompts switch to "tap" wording).</summary>
        public static bool Active { get; private set; }

        CameraRig rig;
        GameObject panel;
        TouchSlider[] sliders = new TouchSlider[2];
        GameObject shutterButton;
        bool touchSeen;
        static Texture2D circleTex, ringTex;
        RawImage shutterGlow, snapImage;
        GameObject shutterHit;
        const string PrefKey = "ShutterShift.TouchMode";
        RectTransform toggleRect;
        Text toggleText;
        static TouchControls instance;

        /// <summary>True if this screen point is on the Touch toggle (so a click there doesn't also continue / raise).</summary>
        public static bool OnToggle(Vector2 screen) =>
            instance && instance.toggleRect && instance.toggleRect.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(instance.toggleRect, screen, null);

        public void Init(CameraRig r)
        {
            rig = r;
            instance = this;
            if (showToggle && PlayerPrefs.HasKey(PrefKey)) mode = (Mode)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey), 0, 2);   // a hidden toggle can't have been used
            if (panel || rig == null || rig.body == null) return;
            var canvas = rig.body.parent as RectTransform;
            if (canvas == null) return;

            panel = new GameObject("TouchControls", typeof(RectTransform));
            var prt = (RectTransform)panel.transform;
            prt.SetParent(canvas, false);
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            prt.SetSiblingIndex(rig.body.GetSiblingIndex() + 1);   // over the camera, under cards / warnings / fades

            sliders[0] = MakeSlider(prt, 0, "FOCUS", new Vector2(0f, 0f), new Vector2(40f, 40f));
            sliders[1] = MakeSlider(prt, 1, "LENS", new Vector2(1f, 0f), new Vector2(-(60f + shutterSize), 40f));
            shutterButton = MakeShutter(prt);
            snapImage = shutterButton.GetComponent<RawImage>();
            if (tapCameraShutter) MakeCameraShutter();
            panel.SetActive(false);
            if (showToggle) MakeToggle(canvas);
        }

        void Cycle()
        {
            mode = (Mode)(((int)mode + 1) % 3);
            PlayerPrefs.SetInt(PrefKey, (int)mode);
            PlayerPrefs.Save();
            if (mode != Mode.Auto) touchSeen = false;
        }

        class TogglePress : MonoBehaviour, IPointerDownHandler
        {
            public TouchControls owner;
            public void OnPointerDown(PointerEventData e) => owner.Cycle();
        }

        void MakeToggle(RectTransform canvas)
        {
            var go = new GameObject("TouchToggle", typeof(RectTransform), typeof(Image));
            toggleRect = (RectTransform)go.transform;
            toggleRect.SetParent(canvas, false);
            toggleRect.anchorMin = toggleRect.anchorMax = toggleRect.pivot = new Vector2(1f, 1f);
            toggleRect.sizeDelta = new Vector2(230f, 52f);
            toggleRect.anchoredPosition = new Vector2(-16f, -16f);
            toggleRect.SetAsLastSibling();   // clickable over cards and fades
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

            var txt = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var lrt = (RectTransform)txt.transform;
            lrt.SetParent(toggleRect, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            toggleText = txt.GetComponent<Text>();
            toggleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            toggleText.fontSize = 26; toggleText.alignment = TextAnchor.MiddleCenter; toggleText.raycastTarget = false;
            toggleText.color = new Color(1f, 1f, 1f, 0.7f);
            go.AddComponent<TogglePress>().owner = this;
        }

        void Update()
        {
            var ts = Touchscreen.current;
            bool tapped = ts != null && ts.primaryTouch.press.wasPressedThisFrame;
            if (tapped) touchSeen = true;
            Active = mode == Mode.On || (mode == Mode.Auto && (Application.isMobilePlatform || touchSeen));
            if (toggleText)
            {
                toggleText.text = mode == Mode.Auto ? (Active ? "Touch: Auto (on)" : "Touch: Auto") : mode == Mode.On ? "Touch: On" : "Touch: Off";
                if (toggleRect.GetSiblingIndex() != toggleRect.parent.childCount - 1) toggleRect.SetAsLastSibling();
            }
            if (rig == null || panel == null) return;

            bool up = rig.Raised && rig.RaiseAmount > 0.85f;
            panel.SetActive(Active && up && (rig.allowKnobs || rig.allowShoot));
            if (panel.activeSelf)
            {
                foreach (var s in sliders) s.root.SetActive(rig.allowKnobs);
                shutterButton.SetActive(rig.allowShoot);
                // pulse SNAP so it's the obvious thing to press
                float p = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                if (snapImage) snapImage.rectTransform.localScale = Vector3.one * (1f + 0.05f * p);
                foreach (var s in sliders) s.UpdateThumb(rig);
            }

            // the camera's own shutter: tappable and glowing while touch is on and shooting is allowed
            bool shutterLive = Active && up && rig.allowShoot;
            if (shutterHit) shutterHit.SetActive(shutterLive);
            if (shutterGlow)
            {
                shutterGlow.gameObject.SetActive(shutterLive);
                float g = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
                shutterGlow.color = new Color(1f, 0.25f, 0.2f, 0.45f + 0.45f * g);
                shutterGlow.rectTransform.localScale = Vector3.one * (1f + 0.08f * g);
            }

            // camera down: a tap anywhere raises it (the touch panel is hidden while it's down)
            if (Active && tapped && !rig.Raised && !OnToggle(ts.primaryTouch.position.ReadValue())) rig.PressRaise();
        }

        void OnDisable() { Active = false; }

        /// <summary>Rewrites mouse/keyboard prompts for touch. Used by the HUD while touch controls are active.</summary>
        public static string Adapt(string text)
        {
            if (!Active || string.IsNullOrEmpty(text)) return text;
            text = text.Replace("Click RIGHT MOUSE or press CTRL to raise the camera", "Tap the screen to raise the camera")
                       .Replace("Turn the knobs to focus: A / D and ← / → (or drag them)", "Swipe FOCUS and LENS to sharpen the picture")
                       .Replace("A / D and ← / → (or drag the knobs) to focus", "Swipe FOCUS and LENS to focus")
                       .Replace("Click to take a picture", "Tap SNAP or the glowing shutter to take a picture")
                       .Replace("CLICK to take a picture", "tap SNAP or the shutter to take a picture")
                       .Replace("Turn the knobs until she's clear", "Swipe FOCUS and LENS until she's clear")
                       .Replace("Raise the camera again", "Tap to raise the camera again");
            return text.Replace("Click", "Tap").Replace("click", "tap").Replace("CLICK", "TAP");
        }

        // ---------- pieces

        class TouchSlider : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public int index;
            public TouchControls owner;
            public GameObject root;
            public RectTransform thumb, track;
            float accum;

            public void OnPointerDown(PointerEventData e) { }   // swallow so the press doesn't raise / shoot
            public void OnBeginDrag(PointerEventData e) { accum = 0f; }

            public void OnDrag(PointerEventData e)
            {
                var rig = owner.rig;
                if (rig == null || !rig.CanTurn) return;
                var canvas = GetComponentInParent<Canvas>();
                float scale = canvas ? canvas.scaleFactor : 1f;
                // a full strip width turns ~2/3 of the knob's range at sensitivity 1
                float perStep = track.rect.width * 1.5f / Mathf.Max(1, rig.Focus.Steps) / owner.sensitivity;
                accum += e.delta.x / scale / perStep;
                while (accum >= 0.5f) { rig.TurnKnob(index, 1); accum -= 1f; }
                while (accum <= -0.5f) { rig.TurnKnob(index, -1); accum += 1f; }
                int pos = rig.Focus.Position[index];
                if (pos <= 0 && accum < 0f || pos >= rig.Focus.Steps && accum > 0f) accum = 0f;
                rig.SetPending(index, accum);
            }

            public void OnEndDrag(PointerEventData e)
            {
                accum = 0f;
                if (owner.rig) owner.rig.SetPending(index, 0f);
            }

            public void UpdateThumb(CameraRig rig)
            {
                float t = rig.Focus.Steps > 0 ? rig.VisualPosition(index) / rig.Focus.Steps : 0.5f;
                float w = track.rect.width - thumb.rect.width;
                thumb.anchoredPosition = new Vector2(-track.rect.width * 0.5f + thumb.rect.width * 0.5f + w * Mathf.Clamp01(t), 0f);
            }
        }

        TouchSlider MakeSlider(RectTransform parent, int index, string label, Vector2 corner, Vector2 offset)
        {
            var go = new GameObject(label + "TouchSlider", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.sizeDelta = new Vector2(sliderWidth, sliderHeight);
            rt.anchoredPosition = offset;
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f * opacity);

            var track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            var trt = (RectTransform)track.transform;
            trt.SetParent(rt, false);
            trt.anchorMin = new Vector2(0f, 0.5f); trt.anchorMax = new Vector2(1f, 0.5f);
            trt.offsetMin = new Vector2(30f, -4f); trt.offsetMax = new Vector2(-30f, 4f);
            var ti = track.GetComponent<Image>();
            ti.color = new Color(1f, 1f, 1f, 0.35f * opacity);
            ti.raycastTarget = false;

            var thumb = new GameObject("Thumb", typeof(RectTransform), typeof(RawImage));
            var hrt = (RectTransform)thumb.transform;
            hrt.SetParent(trt, false);
            hrt.sizeDelta = new Vector2(56f, 56f);
            var hi = thumb.GetComponent<RawImage>();
            hi.texture = Circle();
            hi.color = new Color(1f, 0.89f, 0.76f, opacity);
            hi.raycastTarget = false;

            var txt = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var lrt = (RectTransform)txt.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = new Vector2(0f, 1f); lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.sizeDelta = new Vector2(0f, 44f);
            lrt.anchoredPosition = new Vector2(0f, -4f);
            var t = txt.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 30; t.alignment = TextAnchor.UpperCenter; t.raycastTarget = false;
            t.color = new Color(1f, 1f, 1f, 0.85f * opacity);
            t.text = "◀   " + label + "   ▶";

            var s = go.AddComponent<TouchSlider>();
            s.index = index; s.owner = this; s.root = go; s.thumb = hrt; s.track = trt;
            return s;
        }

        class ShutterPress : MonoBehaviour, IPointerDownHandler
        {
            public TouchControls owner;
            public void OnPointerDown(PointerEventData e) { if (owner.rig) owner.rig.PressShoot(); }
        }

        void MakeCameraShutter()
        {
            var s = rig.shutter;
            if (s == null) return;
            var size = s.rect.size;

            var glow = new GameObject("ShutterGlow", typeof(RectTransform), typeof(RawImage));
            var grt = (RectTransform)glow.transform;
            grt.SetParent(s, false);
            grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(size.x * 1.5f, size.x * 1.5f * 0.75f);
            shutterGlow = glow.GetComponent<RawImage>();
            shutterGlow.texture = Ring();
            shutterGlow.raycastTarget = false;
            glow.SetActive(false);

            shutterHit = new GameObject("ShutterTapArea", typeof(RectTransform), typeof(Image));
            var hrt = (RectTransform)shutterHit.transform;
            hrt.SetParent(s, false);
            hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.sizeDelta = size * shutterHitScale;
            shutterHit.GetComponent<Image>().color = Color.clear;   // invisible, but catches the tap
            shutterHit.AddComponent<ShutterPress>().owner = this;
            shutterHit.SetActive(false);
        }

        static Texture2D Ring()
        {
            if (ringTex) return ringTex;
            const int n = 128;
            ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TouchRing" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = (Mathf.Sqrt(dx * dx + dy * dy) - 0.82f) / 0.1f;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Exp(-d * d));
                }
            ringTex.SetPixels(px);
            ringTex.Apply();
            return ringTex;
        }

        GameObject MakeShutter(RectTransform parent)
        {
            var go = new GameObject("SnapButton", typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(shutterSize, shutterSize);
            rt.anchoredPosition = new Vector2(-40f, 40f);
            var img = go.GetComponent<RawImage>();
            img.texture = Circle();
            img.color = new Color(0.85f, 0.15f, 0.12f, opacity);

            var txt = new GameObject("Label", typeof(RectTransform), typeof(Text));
            var lrt = (RectTransform)txt.transform;
            lrt.SetParent(rt, false);
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            var t = txt.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 44; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
            t.color = Color.white;
            t.text = "SNAP";

            go.AddComponent<ShutterPress>().owner = this;
            return go;
        }

        static Texture2D Circle()
        {
            if (circleTex) return circleTex;
            const int n = 128;
            circleTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "TouchCircle" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float fill = Mathf.Clamp01((0.97f - r) * 40f);
                    px[y * n + x] = new Color(1f, 1f, 1f, fill);
                }
            circleTex.SetPixels(px);
            circleTex.Apply();
            return circleTex;
        }
    }
}
