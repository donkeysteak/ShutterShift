using ShutterShift.Puppets;
using UnityEngine;
using UnityEngine.UI;

namespace ShutterShift
{
    /// <summary>
    /// The LCD. A second orthographic camera (the lens) renders the same world at <see cref="GameConfig.viewfinderZoom"/>
    /// into a RenderTexture; this applies the focus look (blur / double image from the knob scores, D-020)
    /// and the cooldown glitch over the ghost only (D-015).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class Viewfinder : MonoBehaviour
    {
        static readonly int BlurId = Shader.PropertyToID("_Blur");
        static readonly int DoubleId = Shader.PropertyToID("_Double");
        static readonly int GlitchId = Shader.PropertyToID("_Glitch");
        static readonly int GlitchRectId = Shader.PropertyToID("_GlitchRect");
        static readonly int StaticId = Shader.PropertyToID("_Static");
        static readonly int BrightId = Shader.PropertyToID("_Bright");

        public CameraRig rig;
        public Camera worldCamera;
        public Camera lensCamera;
        public RawImage lcd;
        [Tooltip("World point the lens is centred on.")]
        public Vector2 aim = new Vector2(-1.05f, -0.6f);
        public Vector2Int resolution = new Vector2Int(966, 524);

        [Header("Framing")]
        [Tooltip("If set, the lens follows this puppet (its upper body) instead of the fixed aim.")]
        public Puppet follow;
        [Tooltip("Where on the figure to aim: 0 = centre, 0.5 = top of the bounds.")]
        [Range(-0.5f, 0.5f)] public float followHeight = 0.18f;
        [Tooltip("How quickly the lens catches up with the figure (per second).")]
        public float followSpeed = 4f;
        [Tooltip("As the figure gets closer the lens widens so at least this much of it (from the top of the head down) stays in frame.")]
        [Range(0.2f, 1f)] public float keepFigure = 0.55f;
        [Tooltip("Space above the head, as a fraction of the figure's height.")]
        [Range(0f, 0.3f)] public float headroom = 0.06f;

        [Header("State (set by encounter / story)")]
        public Puppet glitchTarget;
        public bool glitch;
        [Range(0f, 1f)] public float staticBurst;
        [Tooltip("1 = picture follows the knobs. 0 = sharp (the brief 'reveal' after a warning).")]
        [Range(0f, 1f)] public float focusLookAmount = 1f;
        [Range(0f, 2f)] public float brightness = 1f;
        [Tooltip("Ghost box padding in viewfinder UV.")]
        public float glitchPadding = 0.015f;

        Material mat;
        RenderTexture rt;
        bool snap = true;
        float halfH = -1f;

        // ---------- playback (the ending: looking back through the photos on the camera)

        Texture playback;
        Text lcdMessage;

        /// <summary>Show a stored photo on the LCD instead of the live lens (null = back to live). No focus blur while it's up.</summary>
        public void ShowPhoto(Texture photo)
        {
            playback = photo;
            if (lcd) lcd.texture = photo != null ? photo : rt;
        }

        /// <summary>Text drawn on the LCD (e.g. an error). Null hides it.</summary>
        public void LcdMessage(string title, string body, Color color)
        {
            if (!lcd) return;
            if (lcdMessage == null)
            {
                var go = new GameObject("LcdMessage", typeof(RectTransform), typeof(Text));
                var r = (RectTransform)go.transform;
                r.SetParent(lcd.rectTransform, false);
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
                r.offsetMin = new Vector2(30f, 20f); r.offsetMax = new Vector2(-30f, -20f);
                lcdMessage = go.GetComponent<Text>();
                lcdMessage.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                lcdMessage.alignment = TextAnchor.MiddleCenter;
                lcdMessage.supportRichText = true;
                lcdMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
                lcdMessage.verticalOverflow = VerticalWrapMode.Overflow;
                lcdMessage.raycastTarget = false;
            }
            bool on = !string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(body);
            lcdMessage.gameObject.SetActive(on);
            if (!on) return;
            lcdMessage.color = color;
            lcdMessage.fontSize = 34;
            lcdMessage.text = $"<size=110><b>{title}</b></size>\n{body}";
        }

        /// <summary>Flicker the LCD message on/off (call every frame while it's up).</summary>
        public void LcdMessageVisible(bool visible) { if (lcdMessage) lcdMessage.enabled = visible; }

        /// <summary>A copy of what the LCD shows right now (the lens image, before the focus effect). Caller owns it.</summary>
        public RenderTexture Capture()
        {
            if (!rt) return null;
            var photo = new RenderTexture(rt.width, rt.height, 0, rt.format) { name = "Photo" };
            photo.Create();
            Graphics.Blit(rt, photo);
            return photo;
        }

        /// <summary>Jump straight to the target next frame (new scene / new fight).</summary>
        public void Snap() => snap = true;

        void Awake()
        {
            rt = new RenderTexture(resolution.x, resolution.y, 16, RenderTextureFormat.ARGB32) { name = "LensRT" };
            rt.Create();
            if (lensCamera) lensCamera.targetTexture = rt;
            if (lcd)
            {
                lcd.texture = rt;
                mat = new Material(lcd.material) { name = "Viewfinder (instance)" };
                lcd.material = mat;
            }
        }

        void OnDestroy()
        {
            if (lensCamera) lensCamera.targetTexture = null;
            if (rt) rt.Release();
            if (mat) Destroy(mat);
        }

        void LateUpdate()
        {
            if (lensCamera && worldCamera)
            {
                float zoom = rig && rig.config ? rig.config.viewfinderZoom : 2f;
                // prototype: the LCD shows 1/zoom of the stage's width
                float worldHalfWidth = worldCamera.orthographicSize * worldCamera.aspect;
                float lensHalfWidth = worldHalfWidth / zoom;
                float baseHalfH = lensHalfWidth / ((float)resolution.x / resolution.y);
                float wantHalfH = baseHalfH;
                Vector2 target = aim;
                if (follow != null && follow.isActiveAndEnabled)
                {
                    var b = follow.VisibleBounds();
                    target = new Vector2(b.center.x, b.center.y + b.size.y * followHeight);
                    // close up: widen so the head and upper body still fit, and never let the frame cut the head
                    float top = b.max.y + b.size.y * headroom;
                    wantHalfH = Mathf.Clamp((b.size.y * keepFigure + b.size.y * headroom) * 0.5f, baseHalfH, worldCamera.orthographicSize);
                    target.y = Mathf.Min(target.y, top - wantHalfH);
                }
                float blend = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
                halfH = halfH < 0f ? wantHalfH : Mathf.Lerp(halfH, wantHalfH, blend);
                Vector3 cur = lensCamera.transform.position;
                Vector2 now = Vector2.Lerp(cur, target, blend);
                if ((cur - worldCamera.transform.position).sqrMagnitude > 900f || snap) { now = target; halfH = wantHalfH; snap = false; }
                lensCamera.orthographicSize = halfH;
                lensCamera.transform.position = new Vector3(now.x, now.y, worldCamera.transform.position.z);
            }
            if (mat == null) return;

            float blur = 0f, dbl = 0f;
            if (rig != null && rig.Focus != null)
            {
                var cfg = rig.config;
                float sA = rig.VisualScore(0), sB = rig.VisualScore(1);   // smooth between clicks
                float eA = (1 - sA) * (1 - sA), eB = (1 - sB) * (1 - sB); // eased: 60% reads soft, 80%+ near sharp
                blur = eA * (cfg ? cfg.maxBlur : 0.022f) * focusLookAmount;
                dbl = eB * (cfg ? cfg.maxDouble : 0.06f) * focusLookAmount;
            }
            if (playback != null) blur = dbl = 0f;   // a stored photo is shown as it was taken
            mat.SetFloat(BlurId, blur);
            mat.SetFloat(DoubleId, dbl < 0.0008f ? 0f : dbl);
            mat.SetFloat(StaticId, staticBurst);
            mat.SetFloat(BrightId, brightness);

            bool g = glitch && glitchTarget != null && glitchTarget.isActiveAndEnabled && lensCamera != null;
            mat.SetFloat(GlitchId, g ? 1f : 0f);
            if (g)
            {
                var b = glitchTarget.VisibleBounds();
                Vector3 a = lensCamera.WorldToViewportPoint(b.min), c = lensCamera.WorldToViewportPoint(b.max);
                mat.SetVector(GlitchRectId, new Vector4(a.x - glitchPadding, a.y - glitchPadding, c.x + glitchPadding, c.y + glitchPadding));
            }
        }
    }
}
