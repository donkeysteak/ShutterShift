using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ShutterShift
{
    /// <summary>
    /// The camera puppet (D-018): reads input, raises/lowers the camera body, turns the knobs, presses the shutter.
    /// It has no fight rules: an <see cref="Encounter"/> or the tutorial listens to <see cref="RaisePressed"/> and
    /// <see cref="ShootPressed"/> and decides what happens.
    /// Controls: right click / Ctrl raise (it stays up) · A/D left knob · ←/→ right knob · left click / Shift shoot.
    /// Gamepad: left stick ↔ left knob · right stick ↔ right knob (analog speed) · LT / LB raise · RT / A shoot.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class CameraRig : MonoBehaviour
    {
        public GameConfig config;

        [Header("Camera body (UI)")]
        public RectTransform body;
        [Tooltip("Child of the body that breathes while raised.")]
        public RectTransform sway;
        public RectTransform shutter;
        public KnobView[] knobs = new KnobView[2];
        public Viewfinder viewfinder;

        [Header("Poses")]
        public Vector2 raisedPosition = new Vector2(0f, 10f);
        [Tooltip("Size of the raised camera (1 = original art size). Above 1 it fills more of the screen.")]
        public float raisedScale = 1.1f;
        public Vector2 loweredPosition = new Vector2(0f, -900f);
        public float loweredTilt = 8f;
        public float loweredScale = 0.85f;
        [Tooltip("Breathing of the raised camera (UI units).")]
        public Vector2 breathe = new Vector2(4f, 3f);

        [Header("Gamepad")]
        [Tooltip("Stick values below this are ignored.")]
        [Range(0f, 0.9f)] public float stickDeadzone = 0.2f;
        [Tooltip("Knob speed with a stick fully over, in steps per second on a 100-step knob (scaled to the actual step count and by how far it's pushed).")]
        public float stickSpeed = 30f;

        [Header("Input gates (set by the story)")]
        public bool allowRaise = true;
        public bool allowKnobs = true;
        public bool allowShoot = true;

        public event Action RaisePressed;
        public event Action ShootPressed;
        public event Action<int, int> KnobTurned;

        public FocusModel Focus { get; private set; }
        public bool Raised { get; private set; }
        /// <summary>0 = lowered, 1 = fully raised (animated).</summary>
        public float RaiseAmount { get; private set; }
        public bool CanTurn => Raised && allowKnobs && enabled;
        public bool ShutterLocked { get; set; }

        readonly float[] held = new float[4];
        readonly float[] holdAccum = new float[2];
        readonly float[] stickAccum = new float[2];
        readonly float[] visual = new float[2];     // smooth knob position (clicks) for the face and the focus look
        readonly float[] pending = new float[2];    // part-turned drag, -0.5..0.5 of a click

        [Header("Smooth knobs")]
        [Tooltip("How quickly the knob face and the focus look catch up with a click (per second). The shot always uses the clicks.")]
        public float knobSmoothing = 28f;

        /// <summary>Animated knob position in clicks (between clicks while turning).</summary>
        public float VisualPosition(int knob) => visual[knob];
        /// <summary>Focus score of the animated position: the viewfinder's look. Shots use <see cref="Focus"/>.</summary>
        public float VisualScore(int knob) => ShotEvaluator.KnobScore(visual[knob], Focus.Target[knob], Focus.Steps, Focus.Tolerance);
        /// <summary>A drag that hasn't reached the next click yet (KnobView).</summary>
        public void SetPending(int knob, float clicks) => pending[knob] = Mathf.Clamp(clicks, -0.5f, 0.5f);
        float shutterDownUntil;
        Vector2 shutterRest;

        void Awake()
        {
            Focus = new FocusModel(config ? config.knobSteps : 100, config ? config.tolerance : 0.3f);
            SnapVisual();
            if (shutter) shutterRest = shutter.anchoredPosition;
            foreach (var k in knobs) if (k) k.rig = this;
            ApplyPose(0f);
            var touch = GetComponent<TouchControls>();
            if (!touch) touch = gameObject.AddComponent<TouchControls>();
            touch.Init(this);
        }

        /// <summary>Raise request from touch (same as right click / Ctrl).</summary>
        public void PressRaise() { if (allowRaise && !Raised) RaisePressed?.Invoke(); }

        /// <summary>Shutter request from touch (same as left click / Shift).</summary>
        public void PressShoot() { if (allowShoot && Raised) ShootPressed?.Invoke(); }

        /// <summary>Swap the tuning (battle test modes): rebuilds the knob grid for the new step count.</summary>
        public void Configure(GameConfig cfg)
        {
            config = cfg;
            Focus = new FocusModel(cfg ? cfg.knobSteps : 100, cfg ? cfg.tolerance : 0.3f);
            holdAccum[0] = holdAccum[1] = stickAccum[0] = stickAccum[1] = 0f;
            SnapVisual();
        }

        void SnapVisual()
        {
            for (int k = 0; k < 2; k++) { visual[k] = Focus.Position[k]; pending[k] = 0f; }
        }

        /// <summary>Reset the focus grid and pick a new solution starting at the configured focus.</summary>
        public void NewPicture(float? startFocus = null)
        {
            Focus.Tolerance = config ? config.tolerance : 0.3f;
            Focus.NewSolution(startFocus ?? (config ? config.startFocus : 60));
        }

        public void SetRaised(bool on, bool instant = false)
        {
            if (Raised == on) return;
            Raised = on;
            Sfx.Play(on ? Sfx.Instance?.raise : Sfx.Instance?.lower);
            if (!on) Array.Clear(held, 0, held.Length);
            if (instant) { RaiseAmount = on ? 1f : 0f; ApplyPose(RaiseAmount); }
        }

        public void TurnKnob(int knob, int steps)
        {
            if (!CanTurn || steps == 0) return;
            if (Focus.Move(knob, steps))
            {
                Sfx.Play(Sfx.Instance?.tick, 0.7f);
                KnobTurned?.Invoke(knob, steps);
            }
        }

        /// <summary>Visual press of the shutter button.</summary>
        public void PressShutter() => shutterDownUntil = Time.unscaledTime + 0.14f;

        void Update()
        {
            ReadInput(Time.deltaTime);
            // the face and the focus look glide between clicks, and show a held key or a drag part-way to the next click
            float follow = 1f - Mathf.Exp(-knobSmoothing * Time.deltaTime);
            for (int k = 0; k < 2; k++)
            {
                float target = Mathf.Clamp(Focus.Position[k] + pending[k] + holdAccum[k] + stickAccum[k], 0f, Focus.Steps);
                visual[k] = Mathf.Abs(target - visual[k]) < 0.001f ? target : Mathf.Lerp(visual[k], target, follow);
            }
            float dur = config ? config.raiseDuration : 0.3f;
            RaiseAmount = Mathf.MoveTowards(RaiseAmount, Raised ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, dur));
            ApplyPose(RaiseAmount);
            if (shutter) shutter.anchoredPosition = shutterRest + (Time.unscaledTime < shutterDownUntil ? new Vector2(0, -6) : Vector2.zero);
        }

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;

            bool raise = (kb != null && (kb.leftCtrlKey.wasPressedThisFrame || kb.rightCtrlKey.wasPressedThisFrame))
                      || (mouse != null && mouse.rightButton.wasPressedThisFrame)
                      || (pad != null && (pad.leftTrigger.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame));
            if (raise && allowRaise && !Raised) RaisePressed?.Invoke();

            bool shoot = (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
                      || (mouse != null && mouse.leftButton.wasPressedThisFrame && !PointerOverUi() && !TouchControls.Active)   // on touch, only SNAP shoots
                      || (pad != null && (pad.rightTrigger.wasPressedThisFrame || pad.buttonSouth.wasPressedThisFrame));
            if (shoot && allowShoot && Raised) ShootPressed?.Invoke();

            // analog sticks: left stick turns the left knob, right stick the right knob; speed follows the push
            if (pad != null)
            {
                Stick(0, pad.leftStick.ReadValue().x, dt);
                Stick(1, pad.rightStick.ReadValue().x, dt);
            }

            if (kb == null) return;
            // taps move one step; holding keeps turning after a short delay (prototype)
            Key(0, kb.aKey, 0, -1, dt);
            Key(1, kb.dKey, 0, +1, dt);
            Key(2, kb.leftArrowKey, 1, -1, dt);
            Key(3, kb.rightArrowKey, 1, +1, dt);
            for (int knob = 0; knob < 2; knob++)
            {
                int dir = 0;
                float delay = config ? config.holdDelay : 0.22f;
                if (knob == 0) { if (held[0] > delay) dir -= 1; if (held[1] > delay) dir += 1; }
                else { if (held[2] > delay) dir -= 1; if (held[3] > delay) dir += 1; }
                if (dir == 0)
                {
                    // let go part-way to the next click: finish the click if it was more than half way
                    if (Mathf.Abs(holdAccum[knob]) >= 0.5f) TurnKnob(knob, holdAccum[knob] > 0 ? 1 : -1);
                    holdAccum[knob] = 0;
                    continue;
                }
                holdAccum[knob] += dir * (config ? config.holdSpeed : 18f) * dt;
                int whole = (int)holdAccum[knob];
                if (whole != 0) { TurnKnob(knob, whole); holdAccum[knob] -= whole; }
            }
        }

        void Stick(int knob, float x, float dt)
        {
            if (Mathf.Abs(x) < stickDeadzone) { stickAccum[knob] = 0f; return; }
            float push = (Mathf.Abs(x) - stickDeadzone) / (1f - stickDeadzone);
            float speed = stickSpeed * Focus.Steps / 100f;                         // same sweep speed whatever the step count
            stickAccum[knob] += Mathf.Sign(x) * push * push * speed * dt;          // squared: fine control near centre
            int whole = (int)stickAccum[knob];
            if (whole != 0) { TurnKnob(knob, whole); stickAccum[knob] -= whole; }
        }

        void Key(int slot, UnityEngine.InputSystem.Controls.KeyControl key, int knob, int dir, float dt)
        {
            if (key.wasPressedThisFrame) { held[slot] = 0f; TurnKnob(knob, dir); }
            if (key.isPressed) held[slot] += dt;
            else held[slot] = 0f;
        }

        static bool PointerOverUi()
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }

        void ApplyPose(float k)
        {
            if (body == null) return;
            float e = 1f - Mathf.Pow(1f - k, 3f); // ease-out, like the prototype's cubic-bezier
            body.anchoredPosition = Vector2.LerpUnclamped(loweredPosition, raisedPosition, e);
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(loweredTilt, -0.6f, e));
            body.localScale = Vector3.one * Mathf.Lerp(loweredScale, raisedScale, e);
            if (sway)
            {
                float t = Time.time;
                sway.anchoredPosition = k > 0.99f ? new Vector2(Mathf.Sin(t * 0.7f) * breathe.x, Mathf.Sin(t * 1.1f) * breathe.y) : Vector2.zero;
            }
        }
    }
}
