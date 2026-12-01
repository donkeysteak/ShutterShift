using UnityEngine;

namespace ShutterShift
{
    /// <summary>One fight's rules (D-015, D-016, D-023, D-026). Kodama = 3 HP, wraith = 10 HP; everything else as the prototype.</summary>
    [CreateAssetMenu(fileName = "Encounter", menuName = "Shutter Shift/Encounter Config")]
    public class EncounterConfig : ScriptableObject
    {
        [Header("Ghost")]
        [Min(1)] public int hp = 10;

        [Header("Approach")]
        [Tooltip("Stage 1 length in seconds. Each later stage is shorter by 'shrink'.")]
        [Min(1f)] public float stageTime = 25f;
        [Range(0f, 0.5f)] public float shrink = 0.2f;
        [Min(1)] public int stages = 5;
        [Tooltip("Partway through stages that have a notice line, it plays (fraction of the stage).")]
        [Range(0.1f, 0.9f)] public float noticeAt = 0.5f;
        public string[] warnTexts = { "Don't blink.", "It's getting closer.", "Don't look away.", "It can see you now.", "It's here." };
        public string[] noticeTexts = { "It noticed you.", "Don't move.", "It knows where you are." };
        [Tooltip("Full-screen warning text duration.")]
        [Min(0.1f)] public float takeoverDuration = 0.9f;

        [Header("Warnings, then she moves (D-026)")]
        [Tooltip("On: she holds her distance and only moves one stage closer when the stage timer runs out. Off: she creeps continuously (prototype).")]
        public bool stepApproach = true;
        [Tooltip("Seconds her one-stage move takes.")]
        [Min(0f)] public float stepMoveTime = 0.6f;
        [Tooltip("Fractions of each stage where she gives a short warning shake: entry i = shake i+1 times (D-028: once at 1/3, twice at 2/3).")]
        public float[] shakeAt = { 1f / 3f, 2f / 3f };
        [Tooltip("Then she screams and shakes non-stop for this many seconds before she moves (shorter on short stages, so it always comes after the last short shake). 0 = none. No shakes at all = the notice lines play instead.")]
        [Min(0f)] public float finalShakeSeconds = 3f;

        [Header("Freeze (D-015)")]
        [Tooltip("Raising the camera freezes the ghost for this long.")]
        [Min(0f)] public float freezeWindow = 8f;
        [Tooltip("She trembles for this long before breaking free.")]
        [Min(0f)] public float trembleTime = 0.6f;
        [Tooltip("After a good photo she recoils, then attacks after this delay.")]
        [Min(0.05f)] public float hitAttackDelay = 0.8f;

        [Header("Attack (D-015)")]
        [Tooltip("Seconds of approach she skips when she lunges.")]
        [Min(0f)] public float lunge = 4f;
        [Tooltip("On the last stage a lunge never leaves less than this.")]
        [Min(0f)] public float lastStageFloor = 1.5f;
        public bool attackOnStageChange = true;
        [Tooltip("Every photo, hit or miss, moves her one stage closer (D-027): a hit after the recoil, a miss at once. Off = a hit ends in a lunge attack, a miss only locks the camera.")]
        public bool advanceOnShot = true;

        [Header("Cooldowns (D-015)")]
        [Tooltip("After a MISS: she glitches and walks; no shot, no freeze.")]
        [Min(0f)] public float missCooldown = 3f;
        [Tooltip("After any attack.")]
        [Min(0f)] public float attackCooldown = 2.5f;

        [Header("Audio")]
        [Tooltip("This ghost's voice when a shot lands. Empty = Sfx.hitVoice (the grudge).")]
        public AudioClip hitVoice;
        [Tooltip("Plays when the human turns into this ghost. Empty = Sfx.scream.")]
        public AudioClip appearVoice;

        public float StageDuration(int stage) => Mathf.Max(1f, stageTime * Mathf.Pow(1f - shrink, stage));
    }
}
