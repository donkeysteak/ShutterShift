using UnityEngine;
using UnityEngine.EventSystems;

namespace ShutterShift
{
    /// <summary>A knob on the camera body: shows its position and turns by mouse drag (around its centre) or scroll.</summary>
    public class KnobView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerDownHandler
    {
        [Tooltip("0 = left knob (focus), 1 = right knob (lens).")]
        public int index;
        public CameraRig rig;
        [Tooltip("The part of the knob art that rotates.")]
        public RectTransform face;

        float dragAccum;
        Vector2 lastDir;
        bool dragging;

        public bool Dragging => dragging;

        void LateUpdate()
        {
            if (rig == null || face == null || rig.Focus == null) return;
            float travel = rig.config ? rig.config.knobTravelDegrees : 270f;
            float t = rig.VisualPosition(index) / rig.Focus.Steps;   // glides between clicks
            // CSS rotate(+) is clockwise; Unity z(+) is counter-clockwise
            face.localRotation = Quaternion.Euler(0f, 0f, -(-travel * 0.5f + t * travel));
        }

        public void OnPointerDown(PointerEventData e) { /* swallow so the click doesn't shoot */ }

        public void OnBeginDrag(PointerEventData e)
        {
            dragging = true;
            dragAccum = 0f;
            lastDir = DirFromCentre(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (rig == null || !rig.CanTurn) return;
            Vector2 dir = DirFromCentre(e);
            if (dir.sqrMagnitude < 1e-4f || lastDir.sqrMagnitude < 1e-4f) { lastDir = dir; return; }
            float deg = -Vector2.SignedAngle(lastDir, dir); // clockwise drag = turn up
            lastDir = dir;
            float travel = rig.config ? rig.config.knobTravelDegrees : 270f;
            float gain = rig.config ? rig.config.dragGain : 1f;
            dragAccum += deg * rig.Focus.Steps / travel * gain;   // same turn per degree whatever the click count
            // commit a click at the half-way point; the face follows the mouse in between
            while (dragAccum >= 0.5f) { rig.TurnKnob(index, 1); dragAccum -= 1f; }
            while (dragAccum <= -0.5f) { rig.TurnKnob(index, -1); dragAccum += 1f; }
            int pos = rig.Focus.Position[index];
            if (pos <= 0 && dragAccum < 0f || pos >= rig.Focus.Steps && dragAccum > 0f) dragAccum = 0f;   // stop at the ends
            rig.SetPending(index, dragAccum);
        }

        public void OnEndDrag(PointerEventData e)
        {
            dragging = false;
            dragAccum = 0f;
            if (rig != null) rig.SetPending(index, 0f);
        }

        public void OnScroll(PointerEventData e)
        {
            if (rig == null || !rig.CanTurn) return;
            rig.TurnKnob(index, e.scrollDelta.y > 0 ? 1 : -1);
        }

        Vector2 DirFromCentre(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local);
            return local - rt.rect.center;
        }
    }
}
