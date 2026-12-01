using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShutterShift.Puppets
{
    /// <summary>
    /// Procedural cutout puppet (UNITY_PUPPET_PROMPT.md).
    /// Hierarchy: Puppet (placement: approach position + size) → Rig (bob, tremble, punch) → torso → joints…
    /// Each puppet keeps its own animation clock, so FreezePose holds exactly this puppet without touching Time.timeScale.
    /// It has no gameplay rules: the encounter / story decide when to call these methods.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public class Puppet : MonoBehaviour
    {
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");

        [Header("Rig (set by the builder)")]
        public string characterName;
        public Transform rig;
        public PuppetPart[] parts = new PuppetPart[0];
        [Tooltip("Height of the puppet at scale 1 (units), measured at rest.")]
        public float restHeight = 5f;
        [Tooltip("Centre of the puppet's bounds at rest, relative to the rig origin (units, scale 1).")]
        public Vector2 restCenter;

        [Header("3D body (optional, the boss wraith)")]
        [Tooltip("Renderers of a 3D body. They get flash / alpha and count for VisibleBounds. Posed by PuppetBody3D.")]
        public Renderer[] meshRenderers = new Renderer[0];
        [Tooltip("Head expressions the 3D body provides (used when there are no 2D head parts).")]
        [Min(0)] public int meshExpressionCount;

        [Header("Approach (0 = distant, 1 = at the player)")]
        [Range(0f, 1f)] [SerializeField] float approach;
        [Tooltip("Centre of the figure when far, in the parent's space.")]
        public Vector2 farAnchor = new Vector2(-2.7f, -0.75f);
        [Tooltip("Centre of the figure when at the player.")]
        public Vector2 nearAnchor = new Vector2(0f, -0.6f);
        [Tooltip("On-screen height of the figure when far / near (units).")]
        public float farHeight = 1.2f, nearHeight = 11.4f;
        [Tooltip("Progress → 0..1 between far and near height. Default follows the prototype's 8 frame heights.")]
        public AnimationCurve heightCurve = DefaultHeightCurve();
        [Tooltip("Progress → 0..1 between far and near anchor.")]
        public AnimationCurve positionCurve = AnimationCurve.Linear(0, 0, 1, 1);
        [Tooltip("Progress → 0..1 arm reach (used while no reach override is set).")]
        public AnimationCurve reachCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.45f, 0.1f), new Keyframe(1, 1));
        [Tooltip("Progress → head tilt (degrees).")]
        public AnimationCurve headTiltCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(1, 7));
        [Tooltip("Progress → motion intensity multiplier.")]
        public AnimationCurve motionCurve = new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 1.8f));

        [Header("Appearance thresholds (progress at which each variant starts)")]
        [Tooltip("One entry per head variant; entry i = progress where variant i takes over. Used while auto.")]
        public float[] expressionThresholds = { 0f, 0.4f, 0.7f, 0.9f };
        public float[] handThresholds = { 0f, 0.55f, 0.8f, 0.9f, 0.97f };
        public bool autoExpression = true;
        public bool autoHands = true;

        [Header("Motion")]
        public float bobAmplitude = 0.06f;
        public float bobSpeed = 1.3f;
        [Tooltip("Idle arm swing (degrees).")]
        public float armSwing = 4f;
        public float armSpeed = 1.1f;
        [Tooltip("Hair / cloth / foliage sway (degrees).")]
        public float swayDegrees = 5f;
        public float swaySpeed = 1.7f;
        [Tooltip("Upper arm / forearm rotation at full reach (degrees, outward-up).")]
        public float reachUpperArm = 100f, reachForearm = 25f;

        [Header("Effects (not held by FreezePose)")]
        [Range(0f, 1f)] public float tremble;
        [Tooltip("Tremble jitter at 1 (units, before scale).")]
        public float trembleAmount = 0.06f;
        [Min(0.1f)] public float punch = 1f;
        [Range(0f, 1f)] public float flash;
        [Range(0f, 1f)] public float alpha = 1f;

        float clock;
        bool frozen;
        float reachOverride = -1f;
        int expression, handPose;
        Vector3 heldBob;
        MaterialPropertyBlock block;
        readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        float lastFlash = -1f, lastAlpha = -1f;

        public float Approach => approach;
        public bool IsFrozen => frozen;
        public int Expression => expression;
        public int HandPose => handPose;
        public int ExpressionCount => Group("head")?.VariantCount ?? meshExpressionCount;
        /// <summary>The puppet's own animation clock (held while frozen). A 3D body poses from this.</summary>
        public float Clock => clock;
        /// <summary>Current arm reach 0..1 (override or reachCurve).</summary>
        public float Reach => reachOverride >= 0f ? reachOverride : Mathf.Clamp01(reachCurve.Evaluate(approach));
        public int HandPoseCount => Mathf.Max(Group("handL")?.VariantCount ?? 0, Group("handR")?.VariantCount ?? 0);

        bool cached;

        void Awake()
        {
            // no reset here: a puppet activated by AppearanceSwitch keeps the staging it was given
            EnsureCached();
            ApplyVariants(force: true);
            Pose();
            Place();
            ApplyRig();
            lastFlash = lastAlpha = -1f;
            ApplyEffects();
        }

        void EnsureCached()
        {
            if (cached) return;
            CacheParts();
            cached = true;
        }

        void OnValidate()
        {
            if (!Application.isPlaying && parts != null && parts.Length > 0 && rig != null)
            {
                CacheParts();
                Place();
            }
        }

        void CacheParts()
        {
            renderers.Clear();
            foreach (var p in parts)
            {
                if (p == null) continue;
                p.parentPart = p.transform.parent ? p.transform.parent.GetComponent<PuppetPart>() : null;
                if (p.art) renderers.Add(p.art);
            }
            lastFlash = lastAlpha = -1f;
        }

        // ---------- public API (prompt: SetApproachProgress, SetExpression, SetHandPose, FreezePose, ResumeMotion, ResetPuppet)

        /// <summary>0 = distant, 1 = at the player. Ignored while frozen (the freeze holds progress).</summary>
        public void SetApproachProgress(float progress)
        {
            if (frozen) return;
            approach = Mathf.Clamp01(progress);
        }

        /// <summary>Pick a head variant and stop following the thresholds (until ResetPuppet or SetAutoAppearance).</summary>
        public void SetExpression(int index)
        {
            autoExpression = false;
            expression = Mathf.Clamp(index, 0, Mathf.Max(0, ExpressionCount - 1));
            ApplyVariants();
        }

        /// <summary>Pick a hand pose for both hands and stop following the thresholds.</summary>
        public void SetHandPose(int index)
        {
            autoHands = false;
            handPose = Mathf.Clamp(index, 0, Mathf.Max(0, HandPoseCount - 1));
            ApplyVariants();
        }

        /// <summary>0..1 arm reach independent of approach; negative = follow reachCurve.</summary>
        public void SetReach(float amount) => reachOverride = amount < 0f ? -1f : Mathf.Clamp01(amount);

        public void SetAutoAppearance(bool expressions, bool hands)
        {
            autoExpression = expressions;
            autoHands = hands;
        }

        /// <summary>Hold every joint, sprite, bob and the clock. Effects (tremble, punch, flash) still play.</summary>
        public void FreezePose()
        {
            frozen = true;
        }

        /// <summary>Resume from the held clock (no snap, no catch-up).</summary>
        public void ResumeMotion()
        {
            frozen = false;
        }

        public void ResetPuppet()
        {
            EnsureCached();
            frozen = false;
            clock = 0f;
            approach = 0f;
            reachOverride = -1f;
            autoExpression = autoHands = true;
            expression = handPose = 0;
            tremble = 0f; punch = 1f; flash = 0f; alpha = 1f;
            foreach (var p in parts) if (p) p.ApplyRest();
            ApplyVariants(force: true);
            Pose();
            Place();
            ApplyEffects();
        }

        /// <summary>
        /// Take over another puppet's approach progress (appearance switch at a shared root).
        /// Anchors and heights are the caller's: set them to match before switching so the figure doesn't jump.
        /// </summary>
        public void CopyStaging(Puppet other)
        {
            if (other == null) return;
            approach = other.approach;
            Place();
        }

        /// <summary>World-space bounds of the visible art (for the viewfinder glitch, hit tests).</summary>
        public Bounds VisibleBounds()
        {
            bool any = false;
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled || r.sprite == null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (meshRenderers != null)
                foreach (var r in meshRenderers)
                {
                    if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (!any) { b = r.bounds; any = true; }
                    else b.Encapsulate(r.bounds);
                }
            return b;
        }

        // ---------- per frame

        void LateUpdate()
        {
            if (!frozen)
            {
                clock += Time.deltaTime * Mathf.Max(0f, motionCurve.Evaluate(approach));
                Place();
                ApplyVariants();
                Pose();
            }
            ApplyRig();
            ApplyEffects();
        }

        void Place()
        {
            float h = Mathf.Lerp(farHeight, nearHeight, heightCurve.Evaluate(approach));
            float s = h / Mathf.Max(0.01f, restHeight);
            Vector2 c = Vector2.LerpUnclamped(farAnchor, nearAnchor, positionCurve.Evaluate(approach));
            transform.localScale = new Vector3(s, s, 1f);
            transform.localPosition = new Vector3(c.x - restCenter.x * s, c.y - restCenter.y * s, transform.localPosition.z);
        }

        void Pose()
        {
            float reach = reachOverride >= 0f ? reachOverride : Mathf.Clamp01(reachCurve.Evaluate(approach));
            float tilt = headTiltCurve.Evaluate(approach);
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p == null) continue;
                string n = p.partName ?? "";
                float extra = 0f;
                if (n.StartsWith("upperArm"))
                {
                    float phase = p.side < 0 ? 0f : 2.1f;
                    extra = p.side * (reachUpperArm * reach + armSwing * (1f - reach * 0.7f) * Mathf.Sin(clock * armSpeed + phase));
                }
                else if (n.StartsWith("forearm") || n.StartsWith("sleeve"))
                {
                    float phase = p.side < 0 ? 0.7f : 2.8f;
                    extra = p.side * (reachForearm * reach + armSwing * 0.6f * Mathf.Sin(clock * armSpeed * 1.3f + phase));
                }
                else if (p.group == "head")
                {
                    extra = tilt * Mathf.Sin(clock * 0.6f) + 1.2f * Mathf.Sin(clock * 0.9f + 1f);
                }
                else if (p.sway == 1)
                {
                    extra = swayDegrees * Mathf.Sin(clock * swaySpeed + i * 0.9f);
                }
                p.transform.localPosition = p.restPosition;
                p.transform.localRotation = Quaternion.Euler(0f, 0f, p.restRotation + extra);
            }
            heldBob = new Vector3(0f, bobAmplitude * Mathf.Sin(clock * bobSpeed), 0f);
            if (rig != null)
                foreach (var p in parts) if (p != null) p.ApplyUpright(rig);
        }

        void ApplyVariants(bool force = false)
        {
            if (autoExpression) expression = ThresholdIndex(expressionThresholds, ExpressionCount);
            if (autoHands) handPose = ThresholdIndex(handThresholds, HandPoseCount);
            foreach (var p in parts)
            {
                if (p == null || p.VariantCount == 0 || p.art == null) continue;
                int want = p.group == "head" ? expression : (p.group == "handL" || p.group == "handR") ? handPose : 0;
                want = Mathf.Clamp(want, 0, p.VariantCount - 1);
                if (force || want != p.CurrentVariant || p.art.sprite != p.variants[want].sprite) p.SetVariant(want);
            }
            // a hand that already contains its forearm/sleeve hides the parent's art (no double sleeves)
            foreach (var p in parts)
                if (p != null && p.art != null) p.art.enabled = true;
            foreach (var p in parts)
            {
                if (p == null || p.Current == null || !p.Current.hideParent || p.parentPart == null || p.parentPart.art == null) continue;
                p.parentPart.art.enabled = false;
            }
        }

        int ThresholdIndex(float[] thresholds, int count)
        {
            if (count <= 1 || thresholds == null || thresholds.Length == 0) return 0;
            int idx = 0;
            for (int i = 0; i < Mathf.Min(count, thresholds.Length); i++)
                if (approach >= thresholds[i]) idx = i;
            return idx;
        }

        void ApplyRig()
        {
            if (rig == null) return;
            Vector3 jitter = Vector3.zero;
            if (tremble > 0f)
                jitter = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * (trembleAmount * tremble);
            // punch scales around the figure's centre, not the rig origin
            Vector3 centre = restCenter;
            rig.localScale = new Vector3(punch, punch, 1f);
            rig.localPosition = centre * (1f - punch) + heldBob + jitter;
        }

        void ApplyEffects()
        {
            if (Mathf.Approximately(flash, lastFlash) && Mathf.Approximately(alpha, lastAlpha)) return;
            lastFlash = flash; lastAlpha = alpha;
            block ??= new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FlashId, flash);
                r.SetPropertyBlock(block);
                var c = r.color; c.a = alpha; r.color = c;
            }
            if (meshRenderers == null) return;
            foreach (var r in meshRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(FlashId, flash);
                block.SetFloat(AlphaId, alpha);
                r.SetPropertyBlock(block);
            }
        }

        PuppetPart Group(string g)
        {
            if (parts == null) return null;
            foreach (var p in parts) if (p != null && p.group == g) return p;
            return null;
        }

        public static AnimationCurve DefaultHeightCurve()
        {
            // prototype frame heights 80,130,200,300,420,520,640,760 px over 8 evenly spaced frames
            float[] h = { 80, 130, 200, 300, 420, 520, 640, 760 };
            var keys = new Keyframe[h.Length];
            for (int i = 0; i < h.Length; i++) keys[i] = new Keyframe(i / 7f, (h[i] - 80f) / 680f);
            var c = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) c.SmoothTangents(i, 0f);
            return c;
        }
    }
}
