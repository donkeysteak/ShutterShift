using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ShutterShift
{
    /// <summary>
    /// Shot feedback inside the viewfinder. HIT: a short hitstop, an overexposed blink and a ring bursting off the ghost.
    /// CRITICAL HIT: a longer freeze, slow motion easing back, a big rotating starburst with a second shockwave,
    /// a brighter blink and a heavier shake. Added by <see cref="Encounter"/> at runtime; tune it on the Systems object.
    /// </summary>
    public class ImpactFx : MonoBehaviour
    {
        [Header("Hit")]
        [Range(0f, 0.2f)] public float hitStop = 0.05f;
        [Range(1f, 2.5f)] public float hitBright = 1.45f;
        public Color hitColor = new Color(1f, 1f, 1f, 0.9f);
        [Min(50f)] public float hitBurstSize = 320f;

        [Header("Critical hit")]
        [Range(0f, 0.4f)] public float critStop = 0.14f;
        [Tooltip("Game speed right after the freeze; it eases back to normal.")]
        [Range(0.05f, 1f)] public float critSlowMo = 0.3f;
        [Range(0f, 1.5f)] public float critSlowMoTime = 0.55f;
        [Range(1f, 2f)] public float critBright = 2f;
        public Color critColor = new Color(0.62f, 0.9f, 1f, 1f);
        [Min(50f)] public float critBurstSize = 620f;

        Viewfinder viewfinder;
        RectTransform layer;
        RawImage burst, ring, ring2;
        Coroutine timeCo, fxCo;
        static Texture2D starTex, ringTex;

        public void Init(Viewfinder vf)
        {
            viewfinder = vf;
            if (layer || vf == null || vf.lcd == null) return;
            // clip everything to the LCD
            var lcd = vf.lcd.rectTransform;
            var go = new GameObject("ImpactFx", typeof(RectTransform), typeof(RectMask2D));
            layer = (RectTransform)go.transform;
            layer.SetParent(lcd, false);
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            burst = MakeImage("Burst", StarTexture());
            ring = MakeImage("Ring", RingTexture());
            ring2 = MakeImage("Ring2", RingTexture());
        }

        RawImage MakeImage(string name, Texture tex)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(layer, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            go.SetActive(false);
            return img;
        }

        void OnDisable()
        {
            Time.timeScale = 1f;
            if (viewfinder) viewfinder.brightness = 1f;
        }

        /// <summary>Play the effect for a good shot. <paramref name="viewport"/> is where the ghost is in the lens (0..1).</summary>
        public void Play(bool critical, Vector2 viewport)
        {
            if (timeCo != null) StopCoroutine(timeCo);
            timeCo = StartCoroutine(TimeCo(critical));
            if (fxCo != null) StopCoroutine(fxCo);
            fxCo = StartCoroutine(FxCo(critical, viewport));
        }

        IEnumerator TimeCo(bool crit)
        {
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(crit ? critStop : hitStop);
            if (crit && critSlowMoTime > 0f)
            {
                for (float t = 0; t < critSlowMoTime; t += Time.unscaledDeltaTime)
                {
                    float k = t / critSlowMoTime;
                    Time.timeScale = Mathf.Lerp(critSlowMo, 1f, k * k);
                    yield return null;
                }
            }
            Time.timeScale = 1f;
            timeCo = null;
        }

        IEnumerator FxCo(bool crit, Vector2 vp)
        {
            if (layer == null) yield break;
            var size = layer.rect.size;
            var at = new Vector2(Mathf.Clamp01(vp.x) * size.x, Mathf.Clamp01(vp.y) * size.y);
            var col = crit ? critColor : hitColor;
            float bigSize = crit ? critBurstSize : hitBurstSize;
            float dur = crit ? 0.55f : 0.28f;
            float bright = crit ? critBright : hitBright;

            Setup(ring, at, col);
            Setup(burst, at, col);
            burst.gameObject.SetActive(crit);
            Setup(ring2, at, col);
            ring2.gameObject.SetActive(crit);
            float spin = Random.Range(0f, 360f);

            for (float t = 0; t < dur + 0.2f; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                // the LCD overexposes, then settles
                if (viewfinder) viewfinder.brightness = Mathf.Lerp(bright, 1f, Mathf.Clamp01(t / (dur * 0.7f)));

                Grow(ring, bigSize * Mathf.Lerp(0.25f, 1f, ease), col, 1f - k);
                if (crit)
                {
                    Grow(burst, bigSize * Mathf.Lerp(0.4f, 1.25f, ease), col, (1f - k) * (1f - k));
                    burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, spin + t * 90f);
                    float k2 = Mathf.Clamp01((t - 0.12f) / dur);   // a second shockwave just behind the first
                    float e2 = 1f - Mathf.Pow(1f - k2, 3f);
                    Grow(ring2, bigSize * 1.5f * Mathf.Lerp(0.2f, 1f, e2), Color.white, k2 > 0f ? (1f - k2) * 0.8f : 0f);
                }
                yield return null;
            }
            ring.gameObject.SetActive(false);
            burst.gameObject.SetActive(false);
            ring2.gameObject.SetActive(false);
            if (viewfinder) viewfinder.brightness = 1f;
            fxCo = null;
        }

        static void Setup(RawImage img, Vector2 at, Color c)
        {
            img.gameObject.SetActive(true);
            img.rectTransform.anchoredPosition = at;
            img.rectTransform.localRotation = Quaternion.identity;
            img.color = c;
        }

        static void Grow(RawImage img, float size, Color c, float alpha)
        {
            img.rectTransform.sizeDelta = new Vector2(size, size);
            c.a *= Mathf.Clamp01(alpha);
            img.color = c;
        }

        // ---------- procedural textures

        static Texture2D StarTexture()
        {
            if (starTex) return starTex;
            const int n = 256;
            starTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ImpactStar" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float rays = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 7f)), 18f) + 0.6f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a * 7f + 1.5f)), 40f);
                    float fall = Mathf.Clamp01(1f - r);
                    float core = Mathf.Exp(-r * r * 40f);
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rays * fall * fall + core));
                }
            starTex.SetPixels(px);
            starTex.Apply();
            return starTex;
        }

        static Texture2D RingTexture()
        {
            if (ringTex) return ringTex;
            const int n = 256;
            ringTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ImpactRing" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float d = (r - 0.85f) / 0.07f;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Exp(-d * d));
                }
            ringTex.SetPixels(px);
            ringTex.Apply();
            return ringTex;
        }
    }
}
