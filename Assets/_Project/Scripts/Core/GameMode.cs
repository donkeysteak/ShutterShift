using UnityEngine;

namespace ShutterShift
{
    /// <summary>
    /// A tuning preset for the battle test scene (D-026): knob clicks, approach speed, freeze and shutter recovery.
    /// It never edits the shared assets: <see cref="MakeGame"/> / <see cref="MakeFight"/> return tuned copies.
    /// Edit the assets in Data/Modes/ to try other numbers; the story keeps using the base GameConfig / EncounterConfig.
    /// </summary>
    [CreateAssetMenu(fileName = "GameMode", menuName = "Shutter Shift/Game Mode")]
    public class GameMode : ScriptableObject
    {
        public string displayName = "Mode";
        [TextArea(2, 4)] public string description;

        [Header("Knobs")]
        [Tooltip("Clicks across a knob's full range. Fewer = bigger clicks, less to turn.")]
        [Min(4)] public int knobSteps = 20;
        [Tooltip("Score falls to 0 this far from the target (fraction of the range). With knobSteps: clicks of slack = steps × tolerance.")]
        [Range(0.05f, 0.8f)] public float tolerance = 0.3f;
        [Tooltip("How sharp each new picture starts (0–100%).")]
        [Range(0, 95)] public int startFocus = 60;
        [Tooltip("Fraction of the knob range per second while a key is held.")]
        [Range(0.05f, 2f)] public float holdSweep = 0.18f;

        [Header("Approach")]
        [Tooltip("1 = the fight's own speed, 1.5 = 50% faster (shorter stages and lunges).")]
        [Min(0.1f)] public float approachSpeed = 1f;
        [Tooltip("On: she holds, shakes 1-2-3 times + scream, then moves a stage. Off: she creeps continuously.")]
        public bool stepApproach = true;
        [Tooltip("Fractions of each stage where she gives a short shake (entry i = i+1 shakes).")]
        public float[] shakeAt = { 1f / 3f, 2f / 3f };
        [Tooltip("Then she screams and shakes non-stop this many seconds before she moves (0 = none).")]
        [Min(0f)] public float finalShakeSeconds = 3f;
        [Tooltip("Every photo, hit or miss, moves her one stage closer.")]
        public bool advanceOnShot = true;

        [Header("Freeze and shutter")]
        [Tooltip("Multiplies how long raising the camera holds her.")]
        [Min(0.1f)] public float freezeScale = 1f;
        [Tooltip("Seconds the camera is locked after a MISS.")]
        [Min(0f)] public float missCooldown = 3f;
        [Tooltip("Seconds the camera is locked after she attacks.")]
        [Min(0f)] public float attackCooldown = 2.5f;
        [Tooltip("Minimum seconds between shots.")]
        [Min(0f)] public float shotDebounce = 0.6f;

        /// <summary>A tuned copy of the global config (the original is untouched).</summary>
        public GameConfig MakeGame(GameConfig source)
        {
            var g = source ? Instantiate(source) : CreateInstance<GameConfig>();
            g.name = $"{(source ? source.name : "GameConfig")} ({displayName})";
            g.knobSteps = knobSteps;
            g.tolerance = tolerance;
            g.startFocus = startFocus;
            g.holdSpeed = Mathf.Max(1f, holdSweep * knobSteps);
            g.shotDebounce = shotDebounce;
            return g;
        }

        /// <summary>A tuned copy of a fight (the original is untouched).</summary>
        public EncounterConfig MakeFight(EncounterConfig source)
        {
            var e = source ? Instantiate(source) : CreateInstance<EncounterConfig>();
            e.name = $"{(source ? source.name : "Encounter")} ({displayName})";
            float speed = Mathf.Max(0.1f, approachSpeed);
            e.stageTime = Mathf.Max(1f, e.stageTime / speed);
            e.lunge /= speed;
            e.stepApproach = stepApproach;
            e.shakeAt = shakeAt != null ? (float[])shakeAt.Clone() : new float[0];
            e.advanceOnShot = advanceOnShot;
            e.finalShakeSeconds = finalShakeSeconds;
            e.freezeWindow *= freezeScale;
            e.missCooldown = missCooldown;
            e.attackCooldown = attackCooldown;
            return e;
        }

        /// <summary>One line for the battle test HUD.</summary>
        public string Summary(EncounterConfig fight)
        {
            float stage = fight ? Mathf.Max(1f, fight.stageTime / Mathf.Max(0.1f, approachSpeed)) : 0f;
            return $"{knobSteps} clicks · {knobSteps * tolerance:0.#} clicks of slack · stage 1 = {stage:0.#}s · " +
                   $"freeze ×{freezeScale:0.##} · miss lock {missCooldown:0.#}s · {(stepApproach ? $"shake 1, 2, then {finalShakeSeconds:0.#}s, then move" : "creeps")}" +
                   (advanceOnShot ? " · each photo = 1 stage" : "");
        }
    }
}
