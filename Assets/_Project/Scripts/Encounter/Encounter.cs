using System.Collections;
using ShutterShift.Puppets;
using UnityEngine;

namespace ShutterShift
{
    /// <summary>
    /// One fight: drives <see cref="EncounterState"/> from the camera's input and turns its events into
    /// puppet motion, viewfinder glitch, sound and HUD feedback. The story yields on <see cref="Play"/>.
    /// </summary>
    public class Encounter : MonoBehaviour
    {
        public GameConfig game;
        public CameraRig rig;
        public Viewfinder viewfinder;
        public Hud hud;

        [Header("Prompts")]
        public string raiseText = "Click RIGHT MOUSE or press CTRL to raise the camera";
        public string focusText = "A / D and ← / → (or drag the knobs) to focus · CLICK to take a picture";
        public string missText = "Too blurry. The camera is recovering…";
        public string hitText = "It's still coming. Raise the camera again.";

        public EncounterState State { get; private set; }
        public bool Running { get; private set; }

        Puppet ghost;
        bool prompts;
        bool everRaised, dropped;
        float heartT;
        Coroutine revealCo, punchCo, flashCo;
        AudioClip hitVoice;
        AudioClip screamVoice;
        RenderTexture lastPhoto;
        ImpactFx impact;
        float shakeLevel;
        [Header("Warning shakes (1, 2 before the final shake)")]
        [Tooltip("How hard each short warning shake jitters her (1 = her normal tremble).")]
        [Range(1f, 6f)] public float warnShakeStrength = 3.5f;
        [Tooltip("Length of each short warning jolt, in seconds.")]
        [Range(0.1f, 1f)] public float warnShakeSeconds = 0.4f;
        Coroutine shakeCo;
        bool aborted;

        /// <summary>End the running fight at once (battle test menu). No win, no jump scare.</summary>
        public void Abort() => aborted = true;

        /// <summary>The last photo taken in this fight (for the ending). The caller owns it; the next fight starts fresh.</summary>
        public RenderTexture TakeLastPhoto()
        {
            var p = lastPhoto;
            lastPhoto = null;
            return p;
        }

        /// <summary>Run a fight to the end. Result: <see cref="State"/>.Mode (Won or Lost).</summary>
        public IEnumerator Play(EncounterConfig config, Puppet ghostPuppet, bool showPrompts)
        {
            ghost = ghostPuppet;
            prompts = showPrompts;
            hitVoice = config && config.hitVoice ? config.hitVoice : Sfx.Instance?.hitVoice;
            screamVoice = config ? config.appearVoice : null;
            if (!impact) impact = GetComponent<ImpactFx>();
            if (!impact) impact = gameObject.AddComponent<ImpactFx>();
            impact.Init(viewfinder);
            aborted = false;
            shakeLevel = 0f;
            if (lastPhoto) { lastPhoto.Release(); Destroy(lastPhoto); lastPhoto = null; }   // a retry drops the lost attempt's photo
            everRaised = dropped = false;
            State = new EncounterState(config, game ? game.shotDebounce : 0.6f);
            Subscribe(true);

            ghost.gameObject.SetActive(true);
            ghost.ResetPuppet();
            viewfinder.glitchTarget = ghost;
            viewfinder.follow = ghost;
            viewfinder.Snap();
            viewfinder.glitch = false;
            viewfinder.staticBurst = 0f;
            viewfinder.focusLookAmount = 1f;
            rig.SetRaised(false, true);
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = true;
            rig.NewPicture();
            rig.RaisePressed += OnRaisePressed;
            rig.ShootPressed += OnShootPressed;
            hud.Hp(State.Hp, State.MaxHp, true);
            Running = true;

            while (State.Mode == EncounterMode.Playing && !aborted)
            {
                State.Tick(Time.deltaTime);
                Present();
                yield return null;
            }

            Running = false;
            rig.RaisePressed -= OnRaisePressed;
            rig.ShootPressed -= OnShootPressed;
            Subscribe(false);
            viewfinder.glitch = false;
            hud.RaisePrompt(null);
            hud.Hint(null);
            hud.Takeover(null, false);
            ghost.tremble = 0f;
            if (shakeCo != null) { StopCoroutine(shakeCo); shakeCo = null; }
            shakeLevel = 0f;

            if (aborted)
            {
                StopAllCoroutines();
                Sfx.StopScream();
                ghost.punch = 1f; ghost.flash = 0f; ghost.alpha = 1f;
                ghost.gameObject.SetActive(false);
                viewfinder.focusLookAmount = 1f;
                viewfinder.staticBurst = 0f;
            }
            else if (State.Mode == EncounterMode.Won) yield return Vanish();
            else yield return JumpScare();
            hud.Hp(0, 1, false);
            rig.SetRaised(false);
        }

        void OnRaisePressed() => State?.Raise();

        void OnShootPressed()
        {
            if (State == null) return;
            var cfg = game;
            State.Shoot(rig.Focus.Evaluate(cfg ? cfg.hitAt : 70, cfg ? cfg.criticalAt : 90));
        }

        void Present()
        {
            ghost.SetApproachProgress(State.Progress);
            float finalShake = State.FinalShaking ? 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(Time.time * 9f)) : 0f;   // D-028: non-stop before she moves
            ghost.tremble = Mathf.Max(Mathf.Max(State.Trembling ? 1f : 0f, shakeLevel), finalShake);
            viewfinder.glitch = State.InCooldown;
            rig.ShutterLocked = !State.ShotReady;
            Sfx.SetMusicPace(State.Progress, State.Frozen);

            bool needRaise = !State.Raised && (prompts ? true : (!everRaised || dropped));
            hud.RaisePrompt(needRaise && !State.TakeoverShowing ? raiseText : null);

            if (State.Stage >= 2)
            {
                heartT -= Time.deltaTime;
                if (heartT <= 0f)
                {
                    heartT = State.Stage >= 4 ? 0.58f : State.Stage == 3 ? 0.85f : 1.15f;
                    Sfx.Heart(State.Stage >= 4 ? 1f : State.Stage == 3 ? 0.92f : 0.85f);   // louder as she gets closer
                }
            }
        }

        // ---------- events

        void Subscribe(bool on)
        {
            var s = State;
            if (on)
            {
                s.RaisedChanged += OnRaised; s.FreezeStarted += OnFreeze; s.FreezeEnded += OnFreezeEnded;
                s.Attacked += OnAttacked; s.Takeover += OnTakeover; s.TakeoverEnded += OnTakeoverEnded;
                s.StageAdvanced += OnStage; s.ShotTaken += OnShot; s.ShotBlocked += OnBlocked; s.SolutionChanged += OnSolution;
                s.Shook += OnShook;
            }
            else
            {
                s.RaisedChanged -= OnRaised; s.FreezeStarted -= OnFreeze; s.FreezeEnded -= OnFreezeEnded;
                s.Attacked -= OnAttacked; s.Takeover -= OnTakeover; s.TakeoverEnded -= OnTakeoverEnded;
                s.StageAdvanced -= OnStage; s.ShotTaken -= OnShot; s.ShotBlocked -= OnBlocked; s.SolutionChanged -= OnSolution;
                s.Shook -= OnShook;
            }
        }

        void OnRaised(bool up)
        {
            rig.SetRaised(up);
            if (up)
            {
                if (!everRaised || prompts) hud.Hint(focusText, 5f);
                everRaised = true;
                dropped = false;
            }
            else dropped = true;
        }

        void OnFreeze(FreezeKind kind)
        {
            ghost.FreezePose();
            Sfx.Play(kind == FreezeKind.Raise ? Sfx.Instance?.hold : Sfx.Instance?.freeze);
            FlashGhost(0.45f, 1f);   // one cold flash as she locks in place
        }

        void OnFreezeEnded() => ghost.ResumeMotion();

        void OnAttacked(bool lunge)
        {
            GameStats.KnockedDown++;
            Sfx.Scream();
            Sfx.Play(Sfx.Instance?.shove);
            hud.AttackFx();
            Punch(1.35f, 0.42f);
            if (prompts && State.Hp < State.MaxHp) hud.Hint(hitText, 3f);
        }

        void OnTakeover(string text)
        {
            hud.Takeover(text, true);
            Sfx.Play(Sfx.Instance?.warn);
        }

        void OnTakeoverEnded()
        {
            hud.Takeover(null, false);
            if (revealCo != null) StopCoroutine(revealCo);
            revealCo = StartCoroutine(Reveal());
        }

        void OnStage(int stage) { }   // no sound: the heartbeat and warning text carry the approach

        void OnShot(ShotResult r)
        {
            rig.PressShutter();
            if (lastPhoto) { lastPhoto.Release(); Destroy(lastPhoto); }
            lastPhoto = viewfinder.Capture();
            GameStats.Shot(r.Outcome);
            Sfx.Play(Sfx.Instance?.shutter);
            hud.Flash(r.IsGood ? 0.9f : 0.55f, r.IsGood ? 0.38f : 0.22f);
            hud.Outcome(r.Outcome, game ? game.outcomeDuration : 1.05f);
            hud.Hp(State.Hp, State.MaxHp);
            switch (r.Outcome)
            {
                case ShotOutcome.Critical:
                    if (Sfx.Instance && Sfx.Instance.critHit) Sfx.Play(Sfx.Instance.critHit, 1.1f);   // heavy, monstrous
                    else { Sfx.Play(Sfx.Instance?.hit); Sfx.Play(Sfx.Instance?.crit, 0.6f); }
                    Sfx.Play(hitVoice, 1.1f);
                    break;
                case ShotOutcome.Hit:
                    Sfx.Play(Sfx.Instance?.hit, 0.8f);
                    Sfx.Play(hitVoice, 0.8f);
                    break;
                default: Sfx.Play(Sfx.Instance?.miss); break;
            }
            if (r.IsGood)
            {
                bool crit = r.Outcome == ShotOutcome.Critical;
                Punch(crit ? 0.84f : 0.94f, crit ? 0.4f : 0.26f);   // recoil; a crit knocks her back harder
                FlashGhost(crit ? 0.5f : 0.3f, crit ? 1f : 0.8f);
                hud.Shake(crit ? 0.45f : 0.25f, crit ? 0.26f : 0.08f);
                if (impact)
                {
                    var vp = new Vector2(0.5f, 0.5f);
                    var lens = viewfinder ? viewfinder.lensCamera : null;
                    if (lens && ghost)
                    {
                        var b = ghost.VisibleBounds();
                        Vector3 p = lens.WorldToViewportPoint(new Vector3(b.center.x, b.center.y + b.size.y * 0.25f, 0f));
                        vp = new Vector2(p.x, p.y);
                    }
                    impact.Play(crit, vp);
                }
            }
            else if (prompts) hud.Hint(missText, 3f);
        }

        void OnBlocked() => Sfx.Play(Sfx.Instance?.empty);

        /// <summary>D-026/D-028: short warning shakes (once, twice), then a scream and a long shake until she moves.</summary>
        void OnShook(int count, bool last)
        {
            if (shakeCo != null) StopCoroutine(shakeCo);
            shakeCo = StartCoroutine(ShakeCo(count, last));
        }

        IEnumerator ShakeCo(int count, bool last)
        {
            if (last && State.Config.finalShakeSeconds > 0f)
            {
                // the long shake: a scream, then Present() keeps her shaking until she moves
                Sfx.Scream(screamVoice);
                hud.Shake(0.45f, 0.1f);
                Punch(1.08f, 0.3f);
                shakeCo = null;
                yield break;
            }
            for (int i = 0; i < count; i++)
            {
                shakeLevel = warnShakeStrength;
                Punch(1.1f, warnShakeSeconds * 0.7f);
                hud.Shake(warnShakeSeconds * 0.6f, 0.05f);   // you feel it even if you're not watching her
                Sfx.Play(Sfx.Instance?.notice, 0.9f);
                yield return new WaitForSeconds(warnShakeSeconds);
                shakeLevel = 0f;
                yield return new WaitForSeconds(0.22f);
            }
            if (last)
            {
                Sfx.Scream(screamVoice);
                hud.Shake(0.45f, 0.1f);
                shakeLevel = 1f;
                yield return new WaitForSeconds(0.5f);
                shakeLevel = 0f;
            }
            shakeCo = null;
        }

        void OnSolution() => rig.NewPicture();

        // ---------- feedback

        IEnumerator Reveal()
        {
            // the sharp picture for a moment after the warning, then static
            viewfinder.focusLookAmount = 0f;
            yield return new WaitForSeconds(0.25f);
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float p = t / 0.35f;
                viewfinder.focusLookAmount = p * p * (3 - 2 * p);
                viewfinder.staticBurst = 1f - p;
                yield return null;
            }
            viewfinder.focusLookAmount = 1f;
            viewfinder.staticBurst = 0f;
        }

        void Punch(float peak, float seconds)
        {
            if (punchCo != null) StopCoroutine(punchCo);
            punchCo = StartCoroutine(PunchCo(peak, seconds));
        }

        IEnumerator PunchCo(float peak, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                ghost.punch = k < 0.25f ? Mathf.Lerp(1f, peak, k / 0.25f) : Mathf.Lerp(peak, 1f, (k - 0.25f) / 0.75f);
                yield return null;
            }
            ghost.punch = 1f;
        }

        void FlashGhost(float seconds, float peak)
        {
            if (flashCo != null) StopCoroutine(flashCo);
            flashCo = StartCoroutine(FlashCo(seconds, peak));
        }

        IEnumerator FlashCo(float seconds, float peak)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                ghost.flash = peak * (k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f);
                yield return null;
            }
            ghost.flash = 0f;
        }

        IEnumerator Vanish()
        {
            ghost.ResumeMotion();
            Sfx.Play(Sfx.Instance?.win);
            yield return new WaitForSeconds(0.4f);
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                float k = t / 1.2f;
                ghost.flash = k;
                ghost.alpha = 1f - k;
                ghost.punch = 1f + k * 0.1f;
                yield return null;
            }
            ghost.gameObject.SetActive(false);
            ghost.alpha = 1f;
            ghost.flash = 0f;
            ghost.punch = 1f;
            yield return new WaitForSeconds(0.4f);
        }

        IEnumerator JumpScare()
        {
            ghost.ResumeMotion();
            ghost.SetApproachProgress(1f);
            Sfx.Play(Sfx.Instance?.death);
            Sfx.Scream();
            hud.Shake(0.9f, 0.25f);
            for (float t = 0; t < 1.1f; t += Time.deltaTime)
            {
                float k = t / 1.1f;
                ghost.punch = k < 0.6f ? Mathf.Lerp(1f, 1.6f, k / 0.6f) : Mathf.Lerp(1.6f, 1.9f, (k - 0.6f) / 0.4f);
                yield return null;
            }
            yield return hud.FadeTo(1f, 0.15f);
            ghost.punch = 1f;
        }
    }
}
