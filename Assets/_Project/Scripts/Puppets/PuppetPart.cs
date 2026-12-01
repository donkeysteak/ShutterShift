using System;
using UnityEngine;

namespace ShutterShift.Puppets
{
    /// <summary>One replacement sprite for a part (a head expression, a hand pose).</summary>
    [Serializable]
    public class PuppetVariant
    {
        public string name;
        public Sprite sprite;
        [Tooltip("Extra offset of the art from the joint (units). Used by the wraith's looming hands.")]
        public Vector2 offset;
        [Tooltip("Rotation that lines this variant up with the base variant.")]
        public float rotation;
        [Tooltip("Size of the art relative to the base variant. >1 = looms toward the viewer.")]
        [Min(0.05f)] public float scale = 1f;
        [Tooltip("Hide the parent's art while this variant shows (the hand already contains a forearm/sleeve).")]
        public bool hideParent;
        [Tooltip("Drawn upright (ignores the arm's rotation): the wraith's looming hands.")]
        public bool upright;
        [Tooltip("Place the art at the parent joint (the elbow) instead of this joint. Used with Upright.")]
        public bool anchorToParent;
        [Tooltip("Sorting order while this variant shows (0 = the part's own order). Looming hands go in front.")]
        public int sortingOrder;
    }

    /// <summary>
    /// A joint of a cutout puppet. The GameObject is the joint (pivot = attachment point);
    /// the art lives on a child "Art" SpriteRenderer so variants can be offset/rotated/scaled
    /// without moving child joints.
    /// </summary>
    [DisallowMultipleComponent]
    public class PuppetPart : MonoBehaviour
    {
        public string partName;
        [Tooltip("head, handL, handR or empty. Groups are switched by SetExpression / SetHandPose.")]
        public string group;
        [Tooltip("-1 = character's right (screen left), +1 = character's left (screen right), 0 = centre.")]
        public int side;
        [Tooltip("1 = secondary motion (hair, cloth, foliage).")]
        public int sway;
        public SpriteRenderer art;
        public PuppetVariant[] variants = new PuppetVariant[0];

        [Tooltip("The part's own sorting order (variants may override it).")]
        public int baseOrder;

        [Header("Rest pose (set by the builder)")]
        public Vector3 restPosition;
        public float restRotation;

        [NonSerialized] public PuppetPart parentPart;
        int current = -1;

        public int VariantCount => variants?.Length ?? 0;
        public int CurrentVariant => current < 0 ? 0 : current;
        public PuppetVariant Current => VariantCount == 0 ? null : variants[CurrentVariant];

        public void CaptureRest()
        {
            restPosition = transform.localPosition;
            restRotation = transform.localEulerAngles.z;
        }

        public void ApplyRest()
        {
            transform.localPosition = restPosition;
            transform.localRotation = Quaternion.Euler(0f, 0f, restRotation);
        }

        /// <summary>Show variant i (clamped). Re-applies even if it is already current.</summary>
        public void SetVariant(int i)
        {
            if (VariantCount == 0 || art == null) return;
            i = Mathf.Clamp(i, 0, VariantCount - 1);
            current = i;
            var v = variants[i];
            art.sprite = v.sprite;
            art.transform.localPosition = new Vector3(v.offset.x, v.offset.y, 0f);
            art.transform.localRotation = Quaternion.Euler(0f, 0f, v.rotation);
            art.transform.localScale = Vector3.one * v.scale;
            art.sortingOrder = v.sortingOrder != 0 ? v.sortingOrder : baseOrder;
        }

        /// <summary>Upright variants: undo the arm's rotation and sit at the chosen joint (called after posing).</summary>
        public void ApplyUpright(Transform space)
        {
            var v = Current;
            if (v == null || !v.upright || art == null) return;
            Transform anchor = v.anchorToParent && parentPart != null ? parentPart.transform : transform;
            art.transform.position = anchor.position + space.TransformVector(new Vector3(v.offset.x, v.offset.y, 0f));
            art.transform.rotation = space.rotation * Quaternion.Euler(0f, 0f, v.rotation);
        }

        public int FindVariant(string variantName)
        {
            for (int i = 0; i < VariantCount; i++)
                if (string.Equals(variants[i].name, variantName, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
