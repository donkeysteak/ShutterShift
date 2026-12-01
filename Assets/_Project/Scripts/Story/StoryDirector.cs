using System;
using System.Collections;
using System.Collections.Generic;
using ShutterShift.Puppets;
using UnityEngine;

namespace ShutterShift
{
    /// <summary>Where a puppet stands and how big it is when it isn't approaching.</summary>
    [Serializable]
    public struct Staging
    {
        public Vector2 position;
        public float height;
        public Staging(float x, float y, float h) { position = new Vector2(x, y); height = h; }
    }

    /// <summary>Sound that plays as a spoken line appears.</summary>
    public enum Cue { None, KidsLaugh, LadyLaugh, LadyScream }

    /// <summary>One spoken line: who's talking (a picture in Resources/Portraits), what they say, and an optional sound.</summary>
    [Serializable]
    public struct Say
    {
        [Tooltip("Picture name in Assets/_Project/Resources/Portraits (no extension). Empty = no face.")]
        public string portrait;
        [TextArea(2, 6)] public string text;
        public Cue cue;
        public Say(string portrait, string text, Cue cue = Cue.None) { this.portrait = portrait; this.text = text; this.cue = cue; }
    }

    /// <summary>
    /// Chapter 1 (D-023): cards → the kids and their mother greet you → morning tutorial photo → her dinner invitation →
    /// night → the kids → kodama 1 (with prompts) → kodama 2 → the lady → wraith boss → blackout, the photos, ERROR, stats.
    /// Game over retries the fight it happened in. All text is editable in the Inspector (Story Text).
    /// </summary>
    public class StoryDirector : MonoBehaviour
    {
        [Header("Systems")]
        public GameConfig game;
        public CameraRig rig;
        public Viewfinder viewfinder;
        public Hud hud;
        public Encounter encounter;
        public AppearanceSwitch appearanceSwitch;
        public SpriteRenderer background;
        public Sprite morning, night;

        [Header("Puppets")]
        public Puppet woman;
        public Puppet boy;
        public Puppet girl;
        public Puppet greenKodama;
        public Puppet ochreKodama;
        public Puppet wraith;

        [Header("Fights")]
        public EncounterConfig kodamaFight;
        public EncounterConfig wraithFight;

        [Header("Staging (world units; camera shows 19.2 × 10.8)")]
        public Staging morningWoman = new Staging(-1.0f, -0.4f, 5.4f);
        public Staging morningBoy = new Staging(-3.4f, -1.7f, 2.9f);
        public Staging morningGirl = new Staging(1.4f, -1.7f, 2.8f);
        public Vector2 morningAim = new Vector2(-1.0f, -0.6f);
        public Staging nightBoy = new Staging(-2.8f, -1.5f, 2.9f);
        public Staging nightGirl = new Staging(0.8f, -1.5f, 2.8f);
        public Staging nightWoman = new Staging(-1.05f, -0.9f, 4.6f);
        public Vector2 nightAim = new Vector2(-1.05f, -0.9f);
        [Tooltip("Where every approaching ghost ends up (centre of the figure).")]
        public Vector2 nearAnchor = new Vector2(0f, -0.6f);

        [Header("Tutorial")]
        [Range(0, 95)] public int tutorialStartFocus = 35;
        public string raisePrompt = "Click RIGHT MOUSE or press CTRL to raise the camera";
        public string focusPrompt = "Turn the knobs to focus: A / D and ← / → (or drag them)";
        public string shootPrompt = "Click to take a picture";
        public string tooBlurry = "Too blurry to take ({0}% sharp). Turn the knobs until she's clear.";
        public string tutorialDone = "Nice shot.";

        [Header("Story Text")]
        [TextArea(3, 8)] public string[] introCards =
        {
            "I escaped the business of the city, meandering through the back streets, only to find myself at the entrance of an inviting forest.",
            "I checked my Gaggle Map to see where I was and found it was either in the past or the future, as there was a building where the forest would be.",
            "With nothing but time on my hands and feet, I took a step and walked through the forest.",
            "I found myself absorbed by the beauty of the forest, until two children came running up the path to meet me."
        };
        [Tooltip("Morning: the kids find you first.")]
        public Say[] kidsGreeting =
        {
            new Say("kids_morning", "\"Hi there, mister! It's been a while since we've seen anyone here.\"", Cue.KidsLaugh),
            new Say("kids_morning", "\"Come with us!\"")
        };
        [Tooltip("Morning: their mother joins them.")]
        public Say[] motherGreeting =
        {
            new Say("mother_calm", "\"Oh! It's been a while since we've welcomed visitors.\"")
        };
        [TextArea(3, 8)] public string[] beforePhotoCards =
        {
            "They pulled me along to a clearing where their mother waited, the morning light catching the three of them just right.\n\nI couldn't resist taking a picture."
        };
        [Tooltip("Morning, after the photo. She's not what she seems.")]
        public Say[] ladyInvite =
        {
            new Say("lady_sus", "\"Thank you for the picture.\"", Cue.LadyLaugh),   // the clip whispers "thank you", then laughs
            new Say("lady_sus", "\"Come back tonight. It's been a while since we've had someone for dinner.\"")
        };
        [TextArea(3, 8)] public string[] afterPhotoCards =
        {
            "She took her children by the hand and led them deeper into the forest without another word.",
            "Her laugh followed me all the way home. Still, I marked the clearing on my map."
        };
        [TextArea(3, 8)] public string[] nightCards =
        {
            "I returned that night, as she'd asked. There were no lights or lanterns, but the moon lit my way back.",
            "The kids were waiting for me, but something about them felt off…"
        };
        [Tooltip("Night: the kids, just before they turn.")]
        public Say[] kidsNight =
        {
            new Say("kids_evil", "\"Thank you for coming, mister.\""),
            new Say("kids_evil", "\"We need to prepare you for dinner.\"")
        };
        [Tooltip("Night: the lady, after you beat her children.")]
        public Say[] ladyFury =
        {
            new Say("lady_evil", "\"WHAT DID YOU DO TO MY CHILDREN?!\"", Cue.LadyScream),
            new Say("lady_evil", "\"You will be mine now.\"")
        };
        [Tooltip("After she's exorcised, before the photos.")]
        [TextArea(3, 8)] public string[] endingCards =
        {
            "The lady disappeared, and I blacked out. All I could remember was her haunting cry.",
            "I woke up in the middle of the city. My memories escape me.",
            "I took a look at my camera and saw these photos…"
        };
        [Tooltip("Seconds each photo stays on the camera screen at the end (a click skips).")]
        [Min(0.5f)] public float photoHold = 2.6f;
        public string errorTitle = "ERROR";
        [TextArea(2, 4)] public string errorBody = "E-13  FILE CORRUPTED\nNo images found on card.";
        public string statsTitle = "We'll be waiting, mister.";
        public string lostTitle = "It reached you.";
        public string lostBody = "Click to try again.";

        [Header("Debug")]
        [Tooltip("Jump straight to a chapter part (0 = start).")]
        public StoryStep startAt = StoryStep.Opening;

        public enum StoryStep { Opening, Tutorial, Night, Kodama1, Kodama2, Wraith }

        void Start()
        {
            AllPuppetsOff();
            rig.SetRaised(false, true);
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = false;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            hud.HideAll();
            if (hud.fade) { hud.fade.gameObject.SetActive(true); hud.fade.alpha = 1f; }

            GameStats.Reset();
            photos.Clear();
            if (startAt <= StoryStep.Opening)
                foreach (var c in introCards) yield return hud.Card(c);

            if (startAt <= StoryStep.Tutorial)
            {
                yield return Tutorial();
                foreach (var c in afterPhotoCards) yield return hud.Card(c);
            }

            if (startAt <= StoryStep.Night)
                foreach (var c in nightCards) yield return hud.Card(c);

            SetNight();
            if (startAt <= StoryStep.Kodama1)
            {
                StageNightKids(boyVisible: true, girlVisible: true);
                yield return hud.FadeTo(0f, 0.8f);
                yield return new WaitForSeconds(0.8f);
                yield return Speak(kidsNight);
                yield return new WaitForSeconds(0.3f);
                yield return Fight(boy, greenKodama, nightBoy, kodamaFight, prompts: true);
            }

            if (startAt <= StoryStep.Kodama2)
            {
                StageNightKids(boyVisible: false, girlVisible: true);
                yield return hud.FadeTo(0f, 0.5f);
                yield return new WaitForSeconds(1f);
                yield return Fight(girl, ochreKodama, nightGirl, kodamaFight, prompts: false);
            }

            // the lady
            AllPuppetsOff();
            Stand(woman, nightWoman);
            woman.alpha = 0f;
            yield return hud.FadeTo(0f, 0.5f);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { woman.alpha = t / 1.5f; yield return null; }
            woman.alpha = 1f;
            yield return Speak(ladyFury);
            yield return Fight(woman, wraith, nightWoman, wraithFight, prompts: false);

            // exorcised: the suspense music gives way to the exorcised screen theme
            if (Sfx.Instance && Sfx.Instance.music) Sfx.Instance.music.Stop();
            Sfx.Stinger(Sfx.Instance ? Sfx.Instance.exorcised : null);
            yield return hud.FadeTo(1f, 1f);
            AllPuppetsOff();

            // the city, the camera, the photos fading away, then nothing
            foreach (var c in endingCards) yield return hud.Card(c);
            yield return CameraPlayback();
            yield return hud.Stats(statsTitle, GameStats.Summary());
        }

        /// <summary>He raises the camera and flicks through the photos on its screen; each one dies, then the card errors.</summary>
        IEnumerator CameraPlayback()
        {
            AllPuppetsOff();
            if (background) background.enabled = false;
            var wc = viewfinder.worldCamera;
            if (wc) { wc.clearFlags = CameraClearFlags.SolidColor; wc.backgroundColor = Color.black; }
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = false;
            viewfinder.follow = null;
            viewfinder.glitch = false;
            viewfinder.staticBurst = 0f;
            viewfinder.brightness = 0f;
            viewfinder.ShowPhoto(photos.Count > 0 ? photos[0] : null);
            rig.SetRaised(true, true);
            yield return hud.FadeTo(0f, 0.8f);
            yield return new WaitForSeconds(0.5f);

            foreach (var p in photos)
            {
                if (p == null) continue;
                viewfinder.ShowPhoto(p);
                Sfx.Play(Sfx.Instance?.tick, 0.8f);   // the review button
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { viewfinder.brightness = t / 0.6f; yield return null; }
                viewfinder.brightness = 1f;
                for (float t = 0; t < photoHold && !(t > 0.3f && Hud.ContinuePressed()); t += Time.deltaTime) yield return null;
                // the file dies: it darkens into static
                for (float t = 0; t < 1.4f; t += Time.deltaTime)
                {
                    float k = t / 1.4f;
                    viewfinder.brightness = 1f - k;
                    viewfinder.staticBurst = Mathf.Sin(k * Mathf.PI) * 0.7f;
                    yield return null;
                }
                viewfinder.brightness = 0f;
                viewfinder.staticBurst = 0f;
                yield return new WaitForSeconds(0.5f);
            }

            // nothing left on the card
            Sfx.StopStinger(0.05f);
            Sfx.Play(Sfx.Instance?.empty);
            viewfinder.LcdMessage(errorTitle, errorBody, new Color(0.95f, 0.12f, 0.1f));
            yield return null;   // never consume the click that opened this
            for (float t = 0; ; t += Time.deltaTime)
            {
                viewfinder.LcdMessageVisible(UnityEngine.Random.value > 0.08f);
                if (t > 0.8f && Hud.ContinuePressed()) break;
                yield return null;
            }
            viewfinder.LcdMessageVisible(true);
            yield return hud.FadeTo(1f, 0.8f);
            viewfinder.LcdMessage(null, null, Color.white);
            viewfinder.ShowPhoto(null);
            viewfinder.brightness = 1f;
            rig.SetRaised(false, true);
        }

        // ---------- dialogue

        readonly List<Texture> photos = new List<Texture>();
        readonly Dictionary<string, Texture2D> faces = new Dictionary<string, Texture2D>();

        Texture2D Face(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (!faces.TryGetValue(name, out var tex))
            {
                tex = Resources.Load<Texture2D>("Portraits/" + name.Trim());
                if (tex == null) Debug.LogWarning($"[Shutter Shift] No portrait Resources/Portraits/{name}");
                faces[name] = tex;
            }
            return tex;
        }

        IEnumerator Speak(Say[] lines)
        {
            if (lines == null) yield break;
            foreach (var l in lines)
            {
                var s = Sfx.Instance;
                if (s)
                {
                    switch (l.cue)
                    {
                        case Cue.KidsLaugh: Sfx.Play(s.kidsLaugh); break;
                        case Cue.LadyLaugh: Sfx.Play(s.ladyLaugh); break;
                        case Cue.LadyScream: Sfx.Scream(s.ladyScream); break;
                    }
                }
                yield return hud.Line(l.text, Face(l.portrait));
            }
        }

        // ---------- tutorial (morning photo)

        IEnumerator Tutorial()
        {
            SetMorning();
            AllPuppetsOff();
            Stand(boy, morningBoy);
            Stand(girl, morningGirl);
            viewfinder.aim = morningAim;
            viewfinder.follow = woman;
            viewfinder.Snap();
            viewfinder.glitch = false;
            viewfinder.focusLookAmount = 1f;

            // the kids find you, then their mother joins them
            yield return hud.FadeTo(0f, 0.8f);
            yield return new WaitForSeconds(0.5f);
            yield return Speak(kidsGreeting);
            Stand(woman, morningWoman);
            woman.alpha = 0f;
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { woman.alpha = t / 1.2f; yield return null; }
            woman.alpha = 1f;
            yield return Speak(motherGreeting);
            foreach (var c in beforePhotoCards) yield return hud.Card(c);

            rig.allowRaise = true;
            rig.allowKnobs = rig.allowShoot = false;
            rig.NewPicture(tutorialStartFocus);
            hud.RaisePrompt(raisePrompt);
            bool raised = false;
            void OnRaise() { raised = true; rig.SetRaised(true); }
            rig.RaisePressed += OnRaise;
            while (!raised) yield return null;
            rig.RaisePressed -= OnRaise;
            hud.RaisePrompt(null);

            // focus first, then the shutter
            rig.allowKnobs = true;
            hud.Hint(focusPrompt);
            bool turned = false;
            void OnTurn(int k, int s) => turned = true;
            rig.KnobTurned += OnTurn;
            float since = 0f;
            while (!turned || since < 0.8f) { if (turned) since += Time.deltaTime; yield return null; }
            rig.KnobTurned -= OnTurn;

            rig.allowShoot = true;
            hud.Hint(focusPrompt + "\n" + shootPrompt);
            bool taken = false;
            void OnShoot()
            {
                int hitAt = game ? game.hitAt : 70;
                int acc = rig.Focus.Accuracy;
                if (acc < hitAt)
                {
                    Sfx.Play(Sfx.Instance?.empty);
                    hud.Hint(string.Format(tooBlurry, acc) + "\n" + shootPrompt);
                    return; // the shutter doesn't fire until it's sharp (D-023)
                }
                taken = true;
                rig.PressShutter();
                Sfx.Play(Sfx.Instance?.shutter);
                hud.Flash(0.9f, 0.38f);
                hud.Outcome(tutorialDone, Hud.HitColor, 1.2f);
            }
            rig.ShootPressed += OnShoot;
            while (!taken)
            {
                hud.FocusMeter($"FOCUS {rig.Focus.Accuracy}%");
                yield return null;
            }
            rig.ShootPressed -= OnShoot;
            hud.FocusMeter(null);
            hud.Hint(null);
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = false;
            yield return new WaitForSeconds(1.2f);
            rig.SetRaised(false);
            yield return new WaitForSeconds(0.5f);

            woman.SetExpression(1);
            yield return Speak(ladyInvite);
            // she leaves, and takes the children with her
            for (float t = 0; t < 1.2f; t += Time.deltaTime)
            {
                float a = 1f - t / 1.2f;
                woman.alpha = a; boy.alpha = a; girl.alpha = a;
                yield return null;
            }
            woman.gameObject.SetActive(false); boy.gameObject.SetActive(false); girl.gameObject.SetActive(false);
            woman.alpha = boy.alpha = girl.alpha = 1f;
            yield return hud.FadeTo(1f, 0.8f);
        }

        // ---------- fights

        IEnumerator Fight(Puppet human, Puppet ghost, Staging from, EncounterConfig cfg, bool prompts)
        {
            viewfinder.aim = nightAim;
            while (true)
            {
                // the human stands there; a flash; the spirit comes toward you
                ghost.gameObject.SetActive(false);
                Stand(human, from);
                yield return new WaitForSeconds(0.6f);
                ConfigureApproach(ghost, from);
                yield return appearanceSwitch.Play(human, ghost);
                Sfx.Scream(cfg ? cfg.appearVoice : null);   // kids → horror kids; others → scream
                yield return new WaitForSeconds(0.4f);

                yield return encounter.Play(cfg, ghost, prompts);
                if (encounter.State.Mode == EncounterMode.Won)
                {
                    GameStats.Exorcised++;
                    var photo = encounter.TakeLastPhoto();
                    if (photo) photos.Add(photo);
                    yield break;
                }
                GameStats.Caught++;

                // game over → failed sting, then the croak, until retry
                Sfx.StopScream();
                Sfx.FailedSequence();
                yield return hud.EndScreen(lostTitle, lostBody, Hud.MissColor);
                Sfx.StopStinger();
                ghost.gameObject.SetActive(false);
                yield return hud.FadeTo(0f, 0.5f);
            }
        }

        void ConfigureApproach(Puppet p, Staging from)
        {
            p.farAnchor = from.position;
            p.nearAnchor = nearAnchor;
            p.farHeight = from.height;
            p.SetAutoAppearance(true, true);
        }

        // ---------- staging helpers

        void Stand(Puppet p, Staging s)
        {
            if (p == null) return;
            p.gameObject.SetActive(true);
            p.farAnchor = p.nearAnchor = s.position;
            float near = p.nearHeight;
            p.farHeight = s.height;
            p.ResetPuppet();
            p.nearHeight = near;
            p.SetExpression(0);
            p.SetHandPose(0);
        }

        void StageNightKids(bool boyVisible, bool girlVisible)
        {
            AllPuppetsOff();
            if (boyVisible) Stand(boy, nightBoy);
            if (girlVisible) Stand(girl, nightGirl);
        }

        void AllPuppetsOff()
        {
            foreach (var p in new[] { woman, boy, girl, greenKodama, ochreKodama, wraith })
                if (p) p.gameObject.SetActive(false);
        }

        void SetMorning()
        {
            if (background) background.sprite = morning;
            if (Sfx.Instance && Sfx.Instance.music) Sfx.Instance.music.Stop();
        }

        void SetNight()
        {
            if (background) background.sprite = night;
            var s = Sfx.Instance;
            if (s && s.music && s.music.clip && !s.music.isPlaying) s.music.Play();
        }
    }
}
