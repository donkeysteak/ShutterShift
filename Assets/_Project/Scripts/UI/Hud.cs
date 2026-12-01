using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ShutterShift
{
    /// <summary>
    /// Everything drawn over the game: prompts, outcome labels, warning takeover, flashes, HP, story cards, end screen.
    /// Built by the scene builder; all text is built-in UI Text.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        [Header("Prompts")]
        public Text raisePrompt;
        public Text hint;
        [Header("Viewfinder")]
        public Text outcome;
        public Text focusMeter;
        [Header("Full screen")]
        public CanvasGroup takeover;
        public Text takeoverText;
        public Image flash;
        public Image attackFx;
        public CanvasGroup fade;
        [Header("Ghost HP")]
        public CanvasGroup hpGroup;
        public Image hpFill;
        [Header("Story")]
        public CanvasGroup card;
        public Text cardText;
        public Text cardContinue;
        public CanvasGroup line;
        public Text lineText;
        [Header("End")]
        public CanvasGroup end;
        public Text endTitle;
        public Text endBody;
        [Header("Shake")]
        public Transform shakeTarget;

        [Header("Warning text (bloody)")]
        [Tooltip("Empty = keep the scene's font (the original).")]
        public Font bloodFont;
        [Min(10)] public int bloodSize = 84;
        public Color bloodColor = new Color(0.66f, 0.02f, 0.03f);
        public Color bloodEdge = new Color(0.16f, 0f, 0f, 1f);
        [Tooltip("Colour of the streaks running down from the letters.")]
        public Color bloodStreak = new Color(0.5f, 0.01f, 0.02f, 1f);
        [Tooltip("Background behind the warning.")]
        public Color bloodBackground = new Color(0.06f, 0f, 0f, 1f);
        [Tooltip("How many streaks run down from the letters.")]
        [Range(0, 30)] public int bloodStreaks = 9;
        [Tooltip("Longest a streak gets, in pixels.")]
        [Range(20f, 600f)] public float bloodStreakLength = 260f;

        public static readonly Color MissColor = new Color(0.88f, 0.33f, 0.33f);
        public static readonly Color HitColor = new Color(0.5f, 0.83f, 0.54f);
        public static readonly Color CritColor = new Color(0.56f, 0.83f, 1f);

        float hintUntil = -1f, outcomeStart = -1f, outcomeDur, outcomePop = 1.4f;
        bool outcomeWobble;
        Coroutine flashCo, attackCo, shakeCo, takeoverCo;
        Vector3 shakeRest;
        Vector2 takeoverRest;

        void Awake()
        {
            if (shakeTarget) shakeRest = shakeTarget.localPosition;
            StyleBlood();
            StyleLine();
            FitScreen();
            HideAll();
        }

        /// <summary>
        /// Phones are wider (or narrower) than 16:9. Expand keeps the whole 1920×1080 layout on screen at any shape,
        /// so the bottom lines, prompts and buttons are never cut off; extra space goes to the sides or top/bottom.
        /// </summary>
        void FitScreen()
        {
            var t = line ? line.transform.parent : card ? card.transform.parent : null;
            var scaler = t ? t.GetComponentInParent<CanvasScaler>() : null;
            if (scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        void StyleLine()
        {
            if (line && line.TryGetComponent<Image>(out var box)) box.color = lineBackground;
        }

        void StyleBlood()
        {
            if (!takeoverText) return;
            if (bloodFont) takeoverText.font = bloodFont;
            takeoverText.fontSize = bloodSize;
            takeoverText.fontStyle = FontStyle.Bold;
            takeoverText.color = bloodColor;
            takeoverText.lineSpacing = 0.9f;

            var go = takeoverText.gameObject;
            var edge = go.GetComponent<Outline>();
            if (!edge) edge = go.AddComponent<Outline>();
            edge.effectColor = bloodEdge;
            edge.effectDistance = new Vector2(3f, -3f);

            takeoverRest = takeoverText.rectTransform.anchoredPosition;
            if (takeover && takeover.TryGetComponent<Image>(out var bg)) bg.color = bloodBackground;
        }

        public void HideAll()
        {
            SetText(raisePrompt, null);
            SetText(hint, null);
            SetText(outcome, null);
            SetText(focusMeter, null);
            Show(takeover, false);
            Show(card, false);
            Show(line, false);
            Show(end, false);
            Show(hpGroup, false);
            if (flash) flash.color = new Color(1, 1, 1, 0);
            if (attackFx) attackFx.color = new Color(attackFx.color.r, attackFx.color.g, attackFx.color.b, 0);
        }

        void Update()
        {
            if (hintUntil > 0 && Time.time >= hintUntil) { SetText(hint, null); hintUntil = -1; }
            if (outcome && outcomeStart >= 0)
            {
                float t = (Time.time - outcomeStart) / outcomeDur;
                if (t >= 1f) { SetText(outcome, null); outcomeStart = -1; }
                else
                {
                    float a = t < 0.15f ? t / 0.15f : t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
                    var c = outcome.color; c.a = a; outcome.color = c;
                    outcome.transform.localScale = Vector3.one * (t < 0.15f ? Mathf.Lerp(outcomePop, 1f, t / 0.15f) : 1f);
                    outcome.transform.localRotation = Quaternion.Euler(0f, 0f, outcomeWobble && t < 0.35f ? Mathf.Sin(t * 60f) * 7f * (1f - t / 0.35f) : 0f);
                }
            }
        }

        // ---------- prompts

        public void RaisePrompt(string text) => SetText(raisePrompt, TouchControls.Adapt(text));

        public void Hint(string text, float seconds = 0f)
        {
            SetText(hint, TouchControls.Adapt(text));
            hintUntil = seconds > 0 ? Time.time + seconds : -1f;
        }

        public void Outcome(string text, Color color, float seconds)
        {
            if (!outcome) return;
            outcome.text = text;
            outcome.color = color;
            outcome.gameObject.SetActive(true);
            outcomeStart = Time.time;
            outcomeDur = Mathf.Max(0.2f, seconds);
        }

        public void Outcome(ShotOutcome o, float seconds)
        {
            outcomePop = o == ShotOutcome.Critical ? 2.2f : o == ShotOutcome.Hit ? 1.6f : 1.4f;
            outcomeWobble = o == ShotOutcome.Critical;
            switch (o)
            {
                case ShotOutcome.Critical: SetText(outcome, null); outcomeStart = -1f; break;   // no label: the crit effect says it
                case ShotOutcome.Hit: SetText(outcome, null); outcomeStart = -1f; break;   // no label: the hit effect says it
                default: Outcome("MISS", MissColor, seconds); break;
            }
        }

        public void FocusMeter(string text) => SetText(focusMeter, text);

        // ---------- full screen

        public void Takeover(string text, bool on)
        {
            if (takeoverText) takeoverText.text = text;
            Show(takeover, on);
            if (takeoverCo != null) StopCoroutine(takeoverCo);
            takeoverCo = null;
            if (!takeoverText) return;
            var rt = takeoverText.rectTransform;
            rt.anchoredPosition = takeoverRest;
            rt.localScale = Vector3.one;
            takeoverText.color = bloodColor;
            foreach (var d in drips) d.root.SetActive(false);
            if (on) takeoverCo = StartCoroutine(Bleed(rt));
        }

        // ---------- blood streaks: thin trickles that run down from the bottoms of the letters and slow as they go

        class Drip { public GameObject root; public RectTransform streak, drop; public float length, speed, delay; }
        readonly System.Collections.Generic.List<Drip> drips = new System.Collections.Generic.List<Drip>();
        static Texture2D dropTex;

        static Texture2D DropTexture()
        {
            if (dropTex) return dropTex;
            const int n = 32;
            dropTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BloodDrop" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01((1f - Mathf.Sqrt(dx * dx + dy * dy)) * 6f);
                    dropTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            dropTex.Apply();
            return dropTex;
        }

        Drip NewDrip(Transform parent)
        {
            var d = new Drip();
            d.root = new GameObject("BloodStreak", typeof(RectTransform));
            var r = (RectTransform)d.root.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = Vector2.zero;

            var line = new GameObject("Streak", typeof(RectTransform), typeof(Image));
            d.streak = (RectTransform)line.transform;
            d.streak.SetParent(r, false);
            d.streak.anchorMin = d.streak.anchorMax = d.streak.pivot = new Vector2(0.5f, 1f);
            line.GetComponent<Image>().raycastTarget = false;

            var drop = new GameObject("Drop", typeof(RectTransform), typeof(RawImage));
            d.drop = (RectTransform)drop.transform;
            d.drop.SetParent(r, false);
            d.drop.anchorMin = d.drop.anchorMax = d.drop.pivot = new Vector2(0.5f, 0.5f);
            var ri = drop.GetComponent<RawImage>();
            ri.texture = DropTexture();
            ri.raycastTarget = false;
            drips.Add(d);
            return d;
        }

        void StartDrips()
        {
            var gen = takeoverText.cachedTextGenerator;
            var verts = gen.verts;
            float ppu = takeoverText.pixelsPerUnit;
            // bottom edge of every visible character (4 verts per character)
            var bottoms = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i + 3 < verts.Count; i += 4)
            {
                float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    var v = verts[i + k].position / ppu;
                    minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x); minY = Mathf.Min(minY, v.y);
                }
                if (maxX - minX > 6f) bottoms.Add(new Vector3(minX, maxX, minY));
            }
            if (bottoms.Count == 0) return;
            for (int i = 0; i < bloodStreaks; i++)
            {
                var d = i < drips.Count ? drips[i] : NewDrip(takeoverText.transform);
                var b = bottoms[Random.Range(0, bottoms.Count)];
                float w = Random.Range(3f, 9f);
                ((RectTransform)d.root.transform).anchoredPosition = new Vector2(Random.Range(b.x + 4f, b.y - 4f), b.z + 10f);
                d.streak.sizeDelta = new Vector2(w, 0f);
                d.streak.GetComponent<Image>().color = bloodStreak;
                d.drop.sizeDelta = new Vector2(w * 1.9f, w * 2.3f);
                d.drop.GetComponent<RawImage>().color = bloodStreak;
                d.drop.anchoredPosition = Vector2.zero;
                d.length = Random.Range(0.25f, 1f) * bloodStreakLength;
                d.speed = Random.Range(0.6f, 1.6f);
                d.delay = Random.Range(0f, 0.5f);
                d.root.SetActive(true);
            }
        }

        void UpdateDrips(float t)
        {
            for (int i = 0; i < drips.Count && i < bloodStreaks; i++)
            {
                var d = drips[i];
                if (!d.root.activeSelf) continue;
                float k = Mathf.Max(0f, t - d.delay) * d.speed;
                float len = d.length * (1f - Mathf.Exp(-k * 1.4f));   // fast at first, then it crawls
                d.streak.sizeDelta = new Vector2(d.streak.sizeDelta.x, len);
                d.drop.anchoredPosition = new Vector2(0f, -len);
            }
        }

        // slam in, then the blood runs (stopped by Takeover(null, false))
        IEnumerator Bleed(RectTransform rt)
        {
            for (float t = 0; t < 0.12f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.12f;
                rt.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, k * k);
                yield return null;
            }
            rt.localScale = Vector3.one;
            StartDrips();
            for (float t = 0; ; t += Time.unscaledDeltaTime)
            {
                UpdateDrips(t);
                var c = bloodColor;
                c.a = Random.value < 0.06f ? 0.55f : 1f;   // the odd flicker
                takeoverText.color = c;
                yield return null;
            }
        }

        public void Flash(float peak, float seconds)
        {
            if (!flash) return;
            if (flashCo != null) StopCoroutine(flashCo);
            flashCo = StartCoroutine(FadeImage(flash, peak, seconds));
        }

        public void AttackFx()
        {
            if (attackFx)
            {
                if (attackCo != null) StopCoroutine(attackCo);
                attackCo = StartCoroutine(Pulse(attackFx, 0.65f));
            }
            Shake(0.32f, 0.16f);
        }

        public void Shake(float seconds, float amount)
        {
            if (!shakeTarget) return;
            if (shakeCo != null) { StopCoroutine(shakeCo); shakeTarget.localPosition = shakeRest; }
            shakeCo = StartCoroutine(ShakeCo(seconds, amount));
        }

        [Header("Health bar")]
        [Tooltip("Show the ghost's health bar during fights.")]
        public bool showHealthBar = false;

        public void Hp(int hp, int max, bool visible = true)
        {
            Show(hpGroup, visible && showHealthBar);
            if (hpFill) hpFill.fillAmount = max > 0 ? hp / (float)max : 0f;
        }

        public IEnumerator FadeTo(float alpha, float seconds)
        {
            if (!fade) yield break;
            fade.gameObject.SetActive(true);
            float a0 = fade.alpha;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                fade.alpha = Mathf.Lerp(a0, alpha, t / seconds);
                yield return null;
            }
            fade.alpha = alpha;
            fade.blocksRaycasts = alpha > 0.5f;
        }

        // ---------- story

        /// <summary>Full-screen text card; waits for click / Space / Enter.</summary>
        public IEnumerator Card(string text)
        {
            if (cardText) cardText.text = text;
            if (cardContinue) cardContinue.text = TouchControls.Active ? "tap to continue" : "click to continue";
            Show(card, true);
            yield return FadeGroup(card, 0f, 1f, 0.35f);
            yield return WaitForContinue();
            yield return FadeGroup(card, 1f, 0f, 0.25f);
            Show(card, false);
        }

        /// <summary>A spoken line over the scene (bottom of screen); waits for continue.</summary>
        public IEnumerator Line(string text) => Line(text, null);

        /// <summary>A spoken line with the speaker's face beside the box (null = no face).</summary>
        public IEnumerator Line(string text, Texture portrait)
        {
            if (lineText) lineText.text = text;
            SetPortrait(portrait);
            Show(line, true);
            yield return FadeGroup(line, 0f, 1f, 0.25f);
            yield return WaitForContinue();
            Show(line, false);
        }

        // ---------- speaker portrait (built at runtime so the existing scene needs no rebuild)

        [Header("Speaker portrait")]
        [Tooltip("Tallest a face gets.")]
        [Min(50)] public float portraitSize = 300f;
        [Tooltip("Widest a face gets (the two kids together are wide).")]
        [Min(50)] public float portraitMaxWidth = 420f;
        [Tooltip("How far the words move down when a face is showing, so they sit beside it.")]
        public float lineTextDrop = 18f;
        [Tooltip("Box behind spoken lines.")]
        public Color lineBackground = new Color(0f, 0f, 0f, 0.75f);
        RawImage portraitImage;
        GameObject portraitFrame;
        Vector2 lineTextMin, lineTextMax;
        TextAnchor lineTextAnchor;
        bool portraitBuilt;

        void BuildPortrait()
        {
            if (portraitBuilt || !line || !lineText) return;
            portraitBuilt = true;
            lineTextMin = lineText.rectTransform.offsetMin;
            lineTextMax = lineText.rectTransform.offsetMax;
            lineTextAnchor = lineText.alignment;

            var frame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            var frt = (RectTransform)frame.transform;
            frt.SetParent(line.transform, false);
            frt.anchorMin = frt.anchorMax = frt.pivot = Vector2.zero;
            frt.sizeDelta = new Vector2(portraitSize, portraitSize);
            frt.anchoredPosition = new Vector2(14f, 0f);   // the head sits on the bottom edge of the box
            frame.GetComponent<Image>().color = Color.clear;   // no backing: just the face
            frame.GetComponent<Image>().raycastTarget = false;

            var pic = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            var prt = (RectTransform)pic.transform;
            prt.SetParent(frt, false);
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = prt.offsetMax = Vector2.zero;
            portraitImage = pic.GetComponent<RawImage>();
            portraitImage.raycastTarget = false;
            portraitFrame = frame;
        }

        void SetPortrait(Texture tex)
        {
            BuildPortrait();
            if (!portraitFrame) return;
            portraitFrame.SetActive(tex != null);
            var rt = lineText.rectTransform;
            if (tex == null)
            {
                rt.offsetMin = lineTextMin;
                rt.offsetMax = lineTextMax;
                lineText.alignment = lineTextAnchor;
                return;
            }
            portraitImage.texture = tex;
            // keep the picture's shape: fit inside portraitMaxWidth × portraitSize, standing on the box's bottom edge
            float k = Mathf.Min(portraitSize / tex.height, portraitMaxWidth / tex.width);
            var size = new Vector2(tex.width * k, tex.height * k);
            ((RectTransform)portraitFrame.transform).sizeDelta = size;
            rt.offsetMin = new Vector2(14f + size.x + 36f, lineTextMin.y - lineTextDrop);
            rt.offsetMax = new Vector2(lineTextMax.x, lineTextMax.y - lineTextDrop);
            lineText.alignment = TextAnchor.MiddleLeft;
        }

        // ---------- ending: photos, error, stats

        [Header("Ending")]
        public Color errorColor = new Color(0.9f, 0.1f, 0.08f);
        CanvasGroup overlay;
        RawImage overlayPhoto;
        Text overlayTitle, overlayBody;

        void BuildOverlay()
        {
            if (overlay) return;
            var canvas = (line ? line.transform.parent : card ? card.transform.parent : null);
            if (!canvas) return;
            var font = cardText ? cardText.font : lineText ? lineText.font : null;

            var root = new GameObject("EndingOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            var rrt = (RectTransform)root.transform;
            rrt.SetParent(canvas, false);
            rrt.anchorMin = Vector2.zero; rrt.anchorMax = Vector2.one; rrt.offsetMin = rrt.offsetMax = Vector2.zero;
            rrt.SetAsLastSibling();
            root.GetComponent<Image>().color = Color.black;
            overlay = root.GetComponent<CanvasGroup>();

            var photo = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
            var prt = (RectTransform)photo.transform;
            prt.SetParent(rrt, false);
            prt.sizeDelta = new Vector2(1352f, 734f);   // the LCD's 966×524, enlarged
            prt.anchoredPosition = new Vector2(0f, 40f);
            overlayPhoto = photo.GetComponent<RawImage>();

            Text MakeText(string name, int size, float y, float h)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Text));
                var t = go.GetComponent<Text>();
                var tr = (RectTransform)go.transform;
                tr.SetParent(rrt, false);
                tr.sizeDelta = new Vector2(1600f, h);
                tr.anchoredPosition = new Vector2(0f, y);
                t.font = font; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter;
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                return t;
            }
            overlayTitle = MakeText("Title", 110, 160f, 180f);
            overlayBody = MakeText("Body", 36, -150f, 520f);
            root.SetActive(false);
        }

        void OverlayReset()
        {
            BuildOverlay();
            if (!overlay) return;
            overlay.gameObject.SetActive(true);
            overlay.transform.SetAsLastSibling();
            overlay.alpha = 1f;
            overlayPhoto.gameObject.SetActive(false);
            overlayTitle.text = overlayBody.text = "";
        }

        /// <summary>Each photo appears, lingers, then fades away into black.</summary>
        public IEnumerator Photos(System.Collections.Generic.IList<Texture> photos, float hold = 2.6f)
        {
            OverlayReset();
            if (!overlay) yield break;
            foreach (var p in photos)
            {
                if (p == null) continue;
                overlayPhoto.texture = p;
                overlayPhoto.gameObject.SetActive(true);
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { overlayPhoto.color = new Color(1, 1, 1, t / 0.6f); yield return null; }
                overlayPhoto.color = Color.white;
                for (float t = 0; t < hold && !ContinuePressed(); t += Time.deltaTime) yield return null;
                // fade away: dims and loses colour, like the file is dying
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    float k = t / 1.6f;
                    overlayPhoto.color = new Color(1f, 1f - k * 0.6f, 1f - k * 0.6f, 1f - k);
                    yield return null;
                }
                overlayPhoto.gameObject.SetActive(false);
                yield return new WaitForSeconds(0.5f);
            }
            yield return new WaitForSeconds(0.8f);
        }

        /// <summary>Blank screen, then a flickering error. Waits for continue.</summary>
        public IEnumerator Error(string title, string body)
        {
            OverlayReset();
            if (!overlay) yield break;
            overlayTitle.color = errorColor;
            overlayBody.color = new Color(0.75f, 0.75f, 0.78f);
            overlayTitle.text = title;
            overlayBody.text = body;
            var trt = overlayTitle.rectTransform;
            var rest = trt.anchoredPosition;
            yield return null;   // never consume the click that opened this
            for (float t = 0; ; t += Time.deltaTime)
            {
                bool on = Random.value > 0.08f;
                overlayTitle.enabled = on;
                trt.anchoredPosition = rest + (Random.value < 0.1f ? Random.insideUnitCircle * 8f : Vector2.zero);
                if (t > 0.6f && ContinuePressed()) break;
                yield return null;
            }
            overlayTitle.enabled = true;
            trt.anchoredPosition = rest;
        }

        /// <summary>Final screen with the run's numbers. Waits for continue.</summary>
        public IEnumerator Stats(string title, string body)
        {
            OverlayReset();
            if (!overlay) yield break;
            overlayTitle.color = new Color(0.62f, 0.05f, 0.05f);   // dark blood red
            overlayBody.color = Color.white;
            overlayTitle.text = title;
            overlayBody.text = body;
            overlay.alpha = 0f;
            yield return FadeGroup(overlay, 0f, 1f, 0.8f);
            yield return null;   // never consume the click that opened this
            while (!ContinuePressed())
            {
                overlayTitle.enabled = Random.value > 0.015f;   // now and then it's gone for a frame
                yield return null;
            }
            overlayTitle.enabled = true;
        }

        public IEnumerator EndScreen(string title, string body, Color titleColor)
        {
            if (endTitle) { endTitle.text = title; endTitle.color = titleColor; }
            if (endBody) endBody.text = TouchControls.Adapt(body);
            Show(end, true);
            yield return FadeGroup(end, 0f, 1f, 0.4f);
            yield return WaitForContinue();
            Show(end, false);
        }

        public static IEnumerator WaitForContinue()
        {
            yield return null; // never consume the click that opened this
            while (!ContinuePressed()) yield return null;
        }

        public static bool ContinuePressed()
        {
            var kb = Keyboard.current;
            var m = Mouse.current;
            var pad = Gamepad.current;
            var touch = Touchscreen.current;
            // a press on the Touch toggle switches touch mode; it doesn't continue
            if (m != null && m.leftButton.wasPressedThisFrame && TouchControls.OnToggle(m.position.ReadValue())) return false;
            if (touch != null && touch.primaryTouch.press.wasPressedThisFrame && TouchControls.OnToggle(touch.primaryTouch.position.ReadValue())) return false;
            return (m != null && m.leftButton.wasPressedThisFrame)
                || (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
                || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame))
                || (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame));
        }

        // ---------- helpers

        static void SetText(Text t, string s)
        {
            if (!t) return;
            bool on = !string.IsNullOrEmpty(s);
            t.gameObject.SetActive(on);
            if (on) t.text = s;
        }

        static void Show(CanvasGroup g, bool on)
        {
            if (!g) return;
            g.gameObject.SetActive(on);
            g.alpha = on ? 1f : 0f;
            g.blocksRaycasts = false;
            g.interactable = false;
        }

        static IEnumerator FadeGroup(CanvasGroup g, float from, float to, float seconds)
        {
            if (!g) yield break;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            g.alpha = to;
        }

        static IEnumerator FadeImage(Image img, float peak, float seconds)
        {
            var c = img.color;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                c.a = peak * (1f - k) * (1f - k);
                img.color = c;
                yield return null;
            }
            c.a = 0;
            img.color = c;
        }

        static IEnumerator Pulse(Image img, float seconds)
        {
            var c = img.color;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                c.a = k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f;
                img.color = c;
                yield return null;
            }
            c.a = 0;
            img.color = c;
        }

        IEnumerator ShakeCo(float seconds, float amount)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = 1f - t / seconds;
                shakeTarget.localPosition = shakeRest + new Vector3(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f), 0f) * amount * k;
                yield return null;
            }
            shakeTarget.localPosition = shakeRest;
            shakeCo = null;
        }
    }
}
