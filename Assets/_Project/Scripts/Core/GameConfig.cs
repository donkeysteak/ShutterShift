using UnityEngine;

namespace ShutterShift
{
    /// <summary>
    /// Global tuning (camera, knobs, focus, scoring). Defaults = the HTML prototype's (GAME_DESIGN rules table).
    /// Per-fight values live in <see cref="EncounterConfig"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Shutter Shift/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Camera (D-018)")]
        [Tooltip("Seconds to raise or lower the camera.")]
        [Min(0.05f)] public float raiseDuration = 0.3f;
        [Tooltip("How much closer the lens sees than your eyes.")]
        [Range(1f, 4f)] public float viewfinderZoom = 2.75f;

        [Header("Knobs (D-020)")]
        [Tooltip("Steps across a knob's full range. 100 = 1% per tap.")]
        [Min(10)] public int knobSteps = 100;
        [Tooltip("Seconds a key is held before it keeps turning.")]
        [Min(0f)] public float holdDelay = 0.22f;
        [Tooltip("Steps per second while a key is held.")]
        [Min(1f)] public float holdSpeed = 18f;
        [Tooltip("Mouse drag: knob steps per degree of drag (270° = full range).")]
        [Min(0.05f)] public float dragGain = 1f;
        [Tooltip("Total rotation of a knob face across its range.")]
        public float knobTravelDegrees = 270f;

        [Header("Focus look (D-020)")]
        [Tooltip("How sharp each new picture starts (0–100%).")]
        [Range(0, 95)] public int startFocus = 60;
        [Tooltip("Score falls to 0 this far from the target (fraction of the knob range).")]
        [Range(0.05f, 0.8f)] public float tolerance = 0.3f;
        [Tooltip("Blur at 0% focus (UV of the viewfinder image). Eased by (1 − score)².")]
        [Range(0f, 0.08f)] public float maxBlur = 0.022f;
        [Tooltip("Double-image offset at 0% focus (UV). Eased by (1 − score)².")]
        [Range(0f, 0.2f)] public float maxDouble = 0.06f;

        [Header("Scoring (D-007)")]
        [Range(0, 100)] public int hitAt = 70;
        [Range(0, 100)] public int criticalAt = 90;

        [Header("Shot")]
        [Tooltip("Debounce between shots.")]
        [Min(0f)] public float shotDebounce = 0.6f;
        [Tooltip("How long MISS / HIT / CRITICAL HIT stays on screen.")]
        [Min(0.2f)] public float outcomeDuration = 1.05f;
    }
}
