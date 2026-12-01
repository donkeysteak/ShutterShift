using System;
using UnityEngine;

namespace ShutterShift
{
    public enum EncounterMode { Playing, Won, Lost }
    public enum FreezeKind { None, Raise, Hit }

    /// <summary>
    /// The fight's rules, ported 1:1 from the HTML prototype's update loop (D-015, D-016).
    /// Pure C#: no scene, no rendering, tested in EditMode. <see cref="Encounter"/> drives it and turns its events into feedback.
    /// Fixed order per tick (as the prototype): photo → cooldown end → freeze → takeover/advance-attack → advance → notice.
    /// </summary>
    public class EncounterState
    {
        public readonly EncounterConfig Config;

        public EncounterMode Mode { get; private set; } = EncounterMode.Playing;
        public float Time { get; private set; }
        public int Stage { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp => Config.hp;
        public bool Raised { get; private set; }
        public bool Frozen { get; private set; }
        public FreezeKind FreezeKind { get; private set; }
        public float FreezeLeft => Frozen ? Mathf.Max(0f, frozenUntil - Time) : 0f;
        public float HoldLeft => holdLeft;
        public bool InCooldown => Time < cdUntil;
        public float CooldownLeft => Mathf.Max(0f, cdUntil - Time);
        public bool Trembling => Frozen && frozenUntil - Time <= Config.trembleTime;
        public bool ShotReady => Mode == EncounterMode.Playing && Raised && !InCooldown && Time >= reactUntil;
        public bool TakeoverShowing => takeoverUntil > 0f;
        public float StageTimeLeft => Mathf.Max(0f, stageEnd - Time);
        public int Shots { get; private set; }
        public int Hits { get; private set; }
        public int Criticals { get; private set; }

        /// <summary>How much of the current stage's time has passed (0..1). Held while frozen.</summary>
        public float StageFraction => stageLen > 0f ? Mathf.Clamp01(1f - (stageEnd - Time) / stageLen) : 0f;
        /// <summary>Warnings so far this stage (D-026/D-028): 1, 2 = short shakes, last = the long shake.</summary>
        public int ShakesThisStage => shakesDone;
        /// <summary>Warnings per stage: the short shakes plus the long final shake.</summary>
        public int ShakeTotal => (Config.shakeAt?.Length ?? 0) + (Config.finalShakeSeconds > 0f ? 1 : 0);
        /// <summary>She's in the long final shake right before she moves (not while pinned by the camera).</summary>
        public bool FinalShaking => Mode == EncounterMode.Playing && !Frozen && Config.finalShakeSeconds > 0f && shakesDone >= ShakeTotal;

        /// <summary>Length of this stage's final shake: finalShakeSeconds, trimmed on short stages to start after the last short shake.</summary>
        float FinalShakeLength()
        {
            var shakes = Config.shakeAt;
            float lastFrac = shakes != null && shakes.Length > 0 ? shakes[shakes.Length - 1] : 0f;
            return Mathf.Min(Config.finalShakeSeconds, stageLen * (1f - lastFrac) * 0.8f);
        }

        /// <summary>0 = start of the approach, 1 = on top of you.</summary>
        public float Progress
        {
            get
            {
                if (Mode == EncounterMode.Lost) return 1f;
                float n = Mathf.Max(1, Config.stages);
                if (Config.stepApproach)
                {
                    // she holds her distance; when a stage runs out she glides one stage closer (D-026)
                    if (Stage == 0) return 0f;
                    float g = stepGlide * stepGlide * (3f - 2f * stepGlide);
                    return Mathf.Min(1f, (Stage - 1 + g) / n);
                }
                return Mathf.Min(1f, (Stage + StageFraction) / n);
            }
        }

        // events (presentation hooks)
        public event Action<bool> RaisedChanged;            // true = raised, false = knocked down
        public event Action<FreezeKind> FreezeStarted;      // fresh freeze only (one flash)
        public event Action FreezeEnded;                     // released quietly or broke free
        public event Action<bool> Attacked;                  // arg: lunged
        public event Action CooldownStarted, CooldownEnded;
        public event Action<string> Takeover;                // full-screen warning text
        public event Action TakeoverEnded;
        public event Action<int> StageAdvanced;
        public event Action<ShotResult> ShotTaken;
        public event Action ShotBlocked;                     // tried to shoot during cooldown
        public event Action SolutionChanged;                 // knobs need a new target
        public event Action<int, bool> Shook;                // warning shakes this stage (1, 2, 3…); true = the last one (she screams)
        public event Action Won, Lost;

        float stageStart, stageLen, stageEnd;
        bool noticeShown;
        float frozenUntil = -1f, holdLeft;
        float cdUntil;
        float advAttackAt = -1f, lastAttackAt = -99f;
        float takeoverUntil = -1f;
        float reactUntil;
        int shakesDone;
        bool advanceAfterRecoil;
        float stepGlide = 1f;
        readonly float shotDebounce;

        public EncounterState(EncounterConfig config, float shotDebounce = 0.6f)
        {
            Config = config ? config : throw new ArgumentNullException(nameof(config));
            this.shotDebounce = shotDebounce;
            Hp = config.hp;
            holdLeft = config.freezeWindow;
            Stage = 0;
            stageStart = 0f;
            stageLen = stageEnd = config.StageDuration(0);
        }

        // ---------------- input

        /// <summary>Right click / Ctrl. Raise only: the camera stays up until her attack knocks it down.</summary>
        public void Raise()
        {
            if (Mode != EncounterMode.Playing || Raised) return;
            Raised = true;
            RaisedChanged?.Invoke(true);
            if (Config.freezeWindow > 0f && !Frozen && !InCooldown)
            {
                if (holdLeft > 0.05f) Freeze(holdLeft, FreezeKind.Raise);
                else Unfreeze(); // no time left: she breaks free at once
            }
        }

        /// <summary>Shutter. The caller evaluates the knobs at this instant.</summary>
        public void Shoot(ShotResult result)
        {
            if (Mode != EncounterMode.Playing || !Raised) return;
            if (InCooldown) { ShotBlocked?.Invoke(); return; }
            if (Time < reactUntil) return;

            Shots++;
            if (result.Outcome == ShotOutcome.Hit) Hits++;
            if (result.Outcome == ShotOutcome.Critical) Criticals++;
            Hp = Mathf.Max(0, Hp - result.Damage);
            reactUntil = Time + shotDebounce;
            ShotTaken?.Invoke(result);

            if (Hp <= 0) { Win(); return; }
            if (result.IsGood)
            {
                Freeze(Config.hitAttackDelay, FreezeKind.Hit);                  // recoil, tremble, then…
                advanceAfterRecoil = Config.advanceOnShot;                      // …a stage closer (D-027) or a lunge attack
            }
            else
            {
                StartCooldown(Config.missCooldown);                             // glitch
                if (Config.advanceOnShot) { Advance(); return; }                // a stage closer at once (D-027); new solution comes with it
            }
            SolutionChanged?.Invoke();                                          // every photo changes the solution
        }

        // ---------------- tick

        public void Tick(float dt)
        {
            if (Mode != EncounterMode.Playing || dt <= 0f) return;
            Time += dt;

            if (cdUntil > 0f && Time >= cdUntil) EndCooldown();

            if (Frozen)
            {
                if (Time >= frozenUntil) Unfreeze();
                else { stageEnd += dt; stageStart += dt; }   // her whole schedule is pushed back while pinned
            }
            if (!Frozen && stepGlide < 1f)
                stepGlide = Config.stepMoveTime > 0f ? Mathf.Min(1f, stepGlide + dt / Config.stepMoveTime) : 1f;
            if (Mode != EncounterMode.Playing) return;

            if (takeoverUntil > 0f && Time >= takeoverUntil) { takeoverUntil = -1f; TakeoverEnded?.Invoke(); }
            if (advAttackAt > 0f && Time >= advAttackAt)
            {
                advAttackAt = -1f;
                if (Frozen) { Frozen = false; FreezeKind = FreezeKind.None; frozenUntil = -1f; FreezeEnded?.Invoke(); }
                Attack(false);
            }
            if (Time >= stageEnd) Advance();
            if (Mode != EncounterMode.Playing) return;

            var shakes = Config.shakeAt;
            int total = ShakeTotal;
            if (total > 0)
            {
                // shake once (1/3), twice (2/3), then scream and shake non-stop for the last seconds before she moves (D-028)
                float frac = StageFraction;
                int due = 0;
                if (shakes != null) for (int i = 0; i < shakes.Length; i++) if (frac >= shakes[i]) due = i + 1;
                if (Config.finalShakeSeconds > 0f && StageTimeLeft <= FinalShakeLength()) due = total;
                if (due > shakesDone)
                {
                    shakesDone = due;
                    Shook?.Invoke(due, due == total);
                }
            }
            else if (!noticeShown && Stage < Config.stages - 2 && Time >= stageStart + stageLen * Config.noticeAt)
            {
                noticeShown = true;
                ShowTakeover(Pick(Config.noticeTexts, Stage));
            }
        }

        // ---------------- rules

        void Freeze(float seconds, FreezeKind kind)
        {
            if (!(seconds > 0f)) return;
            bool fresh = !Frozen;
            Frozen = true;
            FreezeKind = kind;
            frozenUntil = Time + seconds;
            if (fresh) FreezeStarted?.Invoke(kind);
        }

        /// <summary>The freeze ran out: she breaks free and attacks. Every attack refills the window.</summary>
        void Unfreeze()
        {
            Frozen = false;
            FreezeKind = FreezeKind.None;
            frozenUntil = -1f;
            holdLeft = Config.freezeWindow;
            FreezeEnded?.Invoke();
            if (Mode != EncounterMode.Playing) return;
            if (advanceAfterRecoil) { advanceAfterRecoil = false; Advance(); return; }   // D-027: the hit costs a stage (its attack follows)
            Attack(true);
        }

        /// <summary>Cooldown while held by the raised camera: she walks again; unused freeze time is kept.</summary>
        void ReleaseHold()
        {
            holdLeft = Mathf.Max(0f, frozenUntil - Time);
            Frozen = false;
            FreezeKind = FreezeKind.None;
            frozenUntil = -1f;
            FreezeEnded?.Invoke();
        }

        void Attack(bool lunge)
        {
            lastAttackAt = Time;
            holdLeft = Config.freezeWindow;
            if (lunge && Config.lunge > 0f)
            {
                float minEnd = Stage >= Config.stages - 1 ? Time + Config.lastStageFloor : Time;
                float newEnd = Mathf.Max(minEnd, stageEnd - Config.lunge);
                float d = stageEnd - newEnd;
                stageEnd -= d;
                stageStart -= d;
            }
            Attacked?.Invoke(lunge);
            if (Raised) { Raised = false; RaisedChanged?.Invoke(false); }   // her attack knocks the camera down
            StartCooldown(Config.attackCooldown);
        }

        void StartCooldown(float seconds)
        {
            if (Mode != EncounterMode.Playing || !(seconds > 0f)) return;
            if (Frozen && FreezeKind == FreezeKind.Raise) ReleaseHold();
            bool fresh = !InCooldown;
            cdUntil = Mathf.Max(cdUntil, Time + seconds);
            if (fresh) CooldownStarted?.Invoke();
        }

        void EndCooldown()
        {
            cdUntil = 0f;
            CooldownEnded?.Invoke();
            if (Raised && !Frozen && Config.freezeWindow > 0f)
            {
                if (holdLeft > 0.05f) Freeze(holdLeft, FreezeKind.Raise);
                else Unfreeze();
            }
        }

        void Advance()
        {
            if (Stage >= Config.stages - 1) { Lose(); return; }
            string text = Pick(Config.warnTexts, Stage);
            Stage++;
            stageStart = Time;
            stageLen = Config.StageDuration(Stage);
            stageEnd = Time + stageLen;
            noticeShown = false;
            shakesDone = 0;
            stepGlide = 0f;
            StageAdvanced?.Invoke(Stage);
            SolutionChanged?.Invoke();
            ShowTakeover(text);
            // every step closer is also an attack, right after the text clears (not twice in a row)
            if (Config.attackOnStageChange && Time - lastAttackAt > 1.5f) advAttackAt = takeoverUntil + 0.05f;
        }

        void ShowTakeover(string text)
        {
            takeoverUntil = Time + Config.takeoverDuration;
            Takeover?.Invoke(text);
        }

        void Win()
        {
            Mode = EncounterMode.Won;
            Frozen = false;
            FreezeKind = FreezeKind.None;
            Won?.Invoke();
        }

        void Lose()
        {
            Mode = EncounterMode.Lost;
            Frozen = false;
            if (Raised) { Raised = false; RaisedChanged?.Invoke(false); }
            Lost?.Invoke();
        }

        static string Pick(string[] texts, int i)
        {
            if (texts == null || texts.Length == 0) return "";
            return texts[Mathf.Clamp(i, 0, texts.Length - 1)];
        }
    }
}
