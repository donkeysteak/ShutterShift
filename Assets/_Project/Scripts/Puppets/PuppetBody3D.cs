using System.Collections.Generic;
using UnityEngine;

namespace ShutterShift.Puppets
{
    /// <summary>
    /// Poses a rigged 3D body (the boss wraith, Wraith.fbx) from its <see cref="Puppet"/>: the puppet still owns
    /// placement, bob, tremble, punch, flash, alpha and the freeze. This only turns bones, every frame from rest,
    /// using the puppet's clock and approach. Both are held while frozen, so the freeze holds the pose for free.
    /// Rotations are about screen axes (x = right, y = up, toward the camera = -z), since puppets never rotate.
    /// In Unity a positive turn about +x swings a hanging bone toward the camera and an upright bone away from it.
    /// </summary>
    [DefaultExecutionOrder(50)]   // after Puppet.LateUpdate (punch / placement), before the Viewfinder (100)
    public class PuppetBody3D : MonoBehaviour
    {
        public Puppet puppet;
        [Tooltip("One head mesh per expression, in the puppet's expression order.")]
        public Renderer[] heads = new Renderer[0];

        [Header("Lean (degrees, at full approach)")]
        public float spineLean = 8f;
        public float chestLean = 12f;
        public float headLean = 10f;
        [Tooltip("Slow side-to-side roll of the torso.")]
        public float torsoRoll = 3f;
        [Tooltip("Slow head turn left/right.")]
        public float headTurn = 9f;

        [Header("Arms (degrees at full reach)")]
        [Tooltip("Upper arm swings forward toward the camera.")]
        public float reachForward = 65f;
        [Tooltip("Upper arm swings in toward the middle.")]
        public float reachInward = 20f;
        public float forearmBend = 30f;
        public float handCurl = 20f;

        [Header("Hair and robe")]
        [Tooltip("Extra sway multiplier on the puppet's swayDegrees for hair chains.")]
        public float hairSway = 1f;
        [Tooltip("Extra sway multiplier on the puppet's swayDegrees for the robe panels.")]
        public float robeSway = 1.2f;
        [Tooltip("The robe trails away from the camera as she comes closer (degrees at full approach).")]
        public float robeTrail = 14f;

        static readonly Vector3 Right = Vector3.right, Up = Vector3.up, Toward = Vector3.back;

        readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly Dictionary<Transform, Quaternion> rest = new Dictionary<Transform, Quaternion>();
        readonly List<(Transform bone, int chain, int seg)> hair = new List<(Transform, int, int)>();
        readonly List<(Transform bone, int chain, int seg)> robe = new List<(Transform, int, int)>();
        bool bound;
        int shownHead = -1;

        void Awake() => Bind();

        void Bind()
        {
            if (bound) return;
            bound = true;
            if (puppet == null) puppet = GetComponentInParent<Puppet>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;
                rest[t] = t.localRotation;
            }
            int chain = 0;
            foreach (var side in new[] { "R", "L" })
            {
                for (int i = 1; i <= 3; i++) AddChain(hair, $"Hair{i}.{side}", chain, i - 1);
                chain++;
                for (int i = 1; i <= 2; i++) AddChain(hair, $"HairBack{i}.{side}", chain, i - 1);
                chain++;
            }
            chain = 0;
            foreach (var tag in new[] { "F", "FR", "FL", "B", "BR", "BL" })
            {
                for (int i = 1; i <= 3; i++) AddChain(robe, $"Skirt{tag}{i}", chain, i - 1);
                chain++;
            }
        }

        void AddChain(List<(Transform, int, int)> list, string name, int chain, int seg)
        {
            if (bones.TryGetValue(name, out var t)) list.Add((t, chain, seg));
        }

        Transform B(string n) => bones.TryGetValue(n, out var t) ? t : null;

        /// <summary>Rotate a bone by degrees about a world (screen) axis, on top of what's already applied this frame.</summary>
        static void Turn(Transform t, Vector3 worldAxis, float degrees)
        {
            if (t == null || Mathf.Approximately(degrees, 0f)) return;
            Vector3 axis = t.parent ? t.parent.InverseTransformDirection(worldAxis) : worldAxis;
            t.localRotation = Quaternion.AngleAxis(degrees, axis.normalized) * t.localRotation;
        }

        void LateUpdate()
        {
            if (puppet == null) return;
            Bind();

            // the puppet scales x/y only (z stays 1); keep the body's depth in proportion so turns don't shear
            var p = transform.parent;
            if (p != null)
            {
                Vector3 s = p.lossyScale;
                float k = Mathf.Abs(s.z) > 1e-5f ? s.x / s.z : 1f;
                var ls = transform.localScale;
                if (!Mathf.Approximately(ls.z, k * Mathf.Abs(ls.x))) transform.localScale = new Vector3(ls.x, ls.y, k * Mathf.Abs(ls.x));
            }

            foreach (var kv in rest) kv.Key.localRotation = kv.Value;

            float clock = puppet.Clock;
            float a = puppet.Approach;
            float reach = puppet.Reach;
            float tilt = puppet.headTiltCurve.Evaluate(a);
            float sway = puppet.swayDegrees;

            // torso: leans in as she comes closer, slow breathing roll
            Turn(B("Spine"), Right, -spineLean * a);
            Turn(B("Chest"), Right, -chestLean * a - 2f * Mathf.Sin(clock * 0.8f));
            Turn(B("Spine"), Toward, torsoRoll * Mathf.Sin(clock * 0.55f));

            // head: the 2D puppet's tilt, plus a slow searching turn and a lean toward the lens
            var head = B("Head");
            Turn(head, Toward, tilt * Mathf.Sin(clock * 0.6f) + 1.2f * Mathf.Sin(clock * 0.9f + 1f));
            Turn(head, Up, headTurn * (1f - 0.6f * a) * Mathf.Sin(clock * 0.45f));
            Turn(head, Right, -headLean * a);

            // arms: idle swing that turns into a reach toward the camera (side: R = screen left = +1)
            foreach (var (side, sg) in new[] { ("R", 1f), ("L", -1f) })
            {
                float phase = sg > 0 ? 0f : 2.1f;
                float swing = puppet.armSwing * Mathf.Sin(clock * puppet.armSpeed + phase);
                var upper = B($"UpperArm.{side}");
                Turn(upper, Right, reachForward * reach + swing * (1f - reach * 0.7f));
                Turn(upper, Toward, -sg * reachInward * reach);
                Turn(B($"Forearm.{side}"), Right, forearmBend * reach + 0.6f * swing);
                Turn(B($"Hand.{side}"), Right, handCurl * reach + 4f * Mathf.Sin(clock * 1.7f + phase));
            }

            // hair: a wave down each chain
            foreach (var (bone, chain, seg) in hair)
            {
                float w = sway * hairSway * (0.5f + 0.35f * seg);
                Turn(bone, Toward, w * Mathf.Sin(clock * puppet.swaySpeed - seg * 0.7f + chain * 1.3f));
                Turn(bone, Right, 0.5f * w * Mathf.Sin(clock * puppet.swaySpeed * 0.8f - seg * 0.6f + chain * 2.1f));
            }

            // robe: rippling panels that trail behind as she approaches
            foreach (var (bone, chain, seg) in robe)
            {
                float w = sway * robeSway * (0.4f + 0.4f * seg);
                float t = clock * puppet.swaySpeed - seg * 0.8f + chain * 1.05f;
                Turn(bone, Right, w * Mathf.Sin(t) - robeTrail * a * (seg == 0 ? 0.5f : 1f));
                Turn(bone, Toward, 0.7f * w * Mathf.Sin(t * 0.9f + 1.7f));
            }

            ShowHead(puppet.Expression);
        }

        void ShowHead(int index)
        {
            if (heads == null || heads.Length == 0) return;
            index = Mathf.Clamp(index, 0, heads.Length - 1);
            if (index == shownHead) return;
            shownHead = index;
            for (int i = 0; i < heads.Length; i++) if (heads[i]) heads[i].enabled = i == index;
        }
    }
}
