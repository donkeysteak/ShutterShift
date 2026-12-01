using System.Collections;
using ShutterShift.Puppets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ShutterShift
{
    /// <summary>
    /// Battle test scene (D-026): play any fight with any <see cref="GameMode"/>, no story.
    /// Menu: TAB or LEFT / RIGHT picks the fight, 1–3 (or click) picks the mode, ENTER starts.
    /// In a fight: ESC goes back to the menu. After a fight: ENTER plays again, ESC returns to the menu.
    /// The modes tune copies of the configs; the shared assets and the story are untouched.
    /// </summary>
    public class BattleDirector : MonoBehaviour
    {
        [Header("Systems")]
        public GameConfig game;
        public CameraRig rig;
        public Viewfinder viewfinder;
        public Hud hud;
        public Encounter encounter;
        public AppearanceSwitch appearanceSwitch;
        public SpriteRenderer background;
        public Sprite night;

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

        [Header("Modes (Data/Modes)")]
        public GameMode[] modes = new GameMode[0];

        [Header("Staging (copied from the story)")]
        public Staging nightBoy = new Staging(-2.8f, -1.5f, 2.9f);
        public Staging nightGirl = new Staging(0.8f, -1.5f, 2.8f);
        public Staging nightWoman = new Staging(-1.05f, -0.9f, 4.6f);
        public Vector2 nightAim = new Vector2(-1.05f, -0.9f);
        public Vector2 nearAnchor = new Vector2(0f, -0.6f);

        [Header("Start")]
        public int fightIndex = 2;
        public int modeIndex;

        enum Phase { Menu, Fighting, Result }
        Phase phase = Phase.Menu;
        bool startRequested, backRequested, aborted;
        string result = "";
        GameConfig tunedGame;
        EncounterConfig tunedFight;
        GUIStyle box, title, body, small, button, selected;

        static readonly string[] FightNames = { "Kodama (boy, green)", "Kodama (girl, ochre)", "Wraith boss (lady)" };

        void Start()
        {
            AllPuppetsOff();
            hud.HideAll();
            if (hud.fade) { hud.fade.gameObject.SetActive(true); hud.fade.alpha = 0f; }
            rig.SetRaised(false, true);
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = false;
            if (background && night) background.sprite = night;
            var s = Sfx.Instance;
            if (s && s.music && s.music.clip && !s.music.isPlaying) s.music.Play();
            viewfinder.aim = nightAim;
            fightIndex = Mathf.Clamp(fightIndex, 0, FightNames.Length - 1);
            modeIndex = Mathf.Clamp(modeIndex, 0, Mathf.Max(0, modes.Length - 1));
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            while (true)
            {
                phase = Phase.Menu;
                startRequested = backRequested = false;
                while (!startRequested) yield return null;

                bool again = true;
                while (again)
                {
                    yield return Fight();
                    if (aborted) break;                     // ESC mid-fight: straight back to the menu
                    phase = Phase.Result;
                    startRequested = backRequested = false;
                    while (!startRequested && !backRequested) yield return null;
                    again = startRequested;
                }
            }
        }

        IEnumerator Fight()
        {
            phase = Phase.Fighting;
            backRequested = aborted = false;
            var mode = modes.Length > 0 ? modes[Mathf.Clamp(modeIndex, 0, modes.Length - 1)] : null;
            Puppet human, ghost; Staging from; EncounterConfig baseFight;
            switch (fightIndex)
            {
                case 0: human = boy; ghost = greenKodama; from = nightBoy; baseFight = kodamaFight; break;
                case 1: human = girl; ghost = ochreKodama; from = nightGirl; baseFight = kodamaFight; break;
                default: human = woman; ghost = wraith; from = nightWoman; baseFight = wraithFight; break;
            }

            // tuned copies for this fight only
            if (tunedGame) Destroy(tunedGame);
            if (tunedFight) Destroy(tunedFight);
            tunedGame = mode ? mode.MakeGame(game) : Instantiate(game);
            tunedFight = mode ? mode.MakeFight(baseFight) : Instantiate(baseFight);
            rig.Configure(tunedGame);
            encounter.game = tunedGame;

            AllPuppetsOff();
            Stand(human, from);
            yield return new WaitForSeconds(0.6f);
            ghost.farAnchor = from.position;
            ghost.nearAnchor = nearAnchor;
            ghost.farHeight = from.height;
            ghost.SetAutoAppearance(true, true);
            yield return appearanceSwitch.Play(human, ghost);
            Sfx.Scream(tunedFight.appearVoice);
            yield return new WaitForSeconds(0.4f);

            var play = StartCoroutine(encounter.Play(tunedFight, ghost, false));
            while (encounter.Running || encounter.State == null) { if (backRequested) encounter.Abort(); yield return null; }
            yield return play;
            Sfx.StopScream();
            aborted = backRequested;

            var st = encounter.State;
            string outcome = backRequested ? "STOPPED" : st.Mode == EncounterMode.Won ? "WON" : "LOST";
            result = $"{outcome} — {FightNames[fightIndex]} · {(mode ? mode.displayName : "base config")}\n" +
                     $"Time {st.Time:0.0}s · reached stage {st.Stage + 1}/{st.Config.stages} · HP left {st.Hp}/{st.MaxHp}\n" +
                     $"Shots {st.Shots} · hits {st.Hits} · criticals {st.Criticals} · misses {st.Shots - st.Hits - st.Criticals}";
            Debug.Log("[Battle test] " + result.Replace("\n", " | "));
            AllPuppetsOff();
            rig.allowRaise = rig.allowKnobs = rig.allowShoot = false;
            hud.HideAll();
            if (hud.fade) hud.fade.alpha = 0f;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            switch (phase)
            {
                case Phase.Menu:
                    if (kb.tabKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) fightIndex = (fightIndex + 1) % FightNames.Length;
                    if (kb.leftArrowKey.wasPressedThisFrame) fightIndex = (fightIndex + FightNames.Length - 1) % FightNames.Length;
                    if (kb.digit1Key.wasPressedThisFrame) modeIndex = 0;
                    if (kb.digit2Key.wasPressedThisFrame && modes.Length > 1) modeIndex = 1;
                    if (kb.digit3Key.wasPressedThisFrame && modes.Length > 2) modeIndex = 2;
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) startRequested = true;
                    break;
                case Phase.Fighting:
                    if (kb.escapeKey.wasPressedThisFrame) backRequested = true;
                    break;
                case Phase.Result:
                    if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) startRequested = true;
                    if (kb.escapeKey.wasPressedThisFrame) backRequested = true;
                    break;
            }
        }

        // ---------- IMGUI (test tool, like PuppetPreview)

        void Styles()
        {
            if (box != null) return;
            box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(18, 18, 14, 14) };
            box.normal.background = Tex(new Color(0, 0, 0, 0.82f));
            title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
            body = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            small.normal.textColor = new Color(0.8f, 0.8f, 0.8f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 17, wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 6, 6) };
            selected = new GUIStyle(button) { fontStyle = FontStyle.Bold };
            selected.normal.textColor = selected.hover.textColor = new Color(1f, 0.85f, 0.4f);
        }

        static Texture2D Tex(Color c)
        {
            var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t;
        }

        void OnGUI()
        {
            Styles();
            float s = Screen.height / 1080f;
            var m = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = 1080f;

            if (phase == Phase.Menu)
            {
                var r = new Rect(w / 2 - 430, 110, 860, 820);
                GUILayout.BeginArea(r, box);
                GUILayout.Label("Battle test", title);
                GUILayout.Label("Pick a fight and a mode, then ENTER (or Start). ESC in a fight returns here.", small);
                GUILayout.Space(10);
                GUILayout.Label("Fight  (TAB or LEFT / RIGHT)", body);
                for (int i = 0; i < FightNames.Length; i++)
                    if (GUILayout.Button((i == fightIndex ? "> " : "   ") + FightNames[i], i == fightIndex ? selected : button)) fightIndex = i;
                GUILayout.Space(10);
                GUILayout.Label("Mode  (1 / 2 / 3)", body);
                var fight = fightIndex == 2 ? wraithFight : kodamaFight;
                for (int i = 0; i < modes.Length; i++)
                {
                    var md = modes[i]; if (!md) continue;
                    string label = $"{(i == modeIndex ? "> " : "   ")}{i + 1}. {md.displayName}\n      {md.description}\n      {md.Summary(fight)}";
                    if (GUILayout.Button(label, i == modeIndex ? selected : button, GUILayout.MinHeight(86))) modeIndex = i;
                }
                if (modes.Length == 0) GUILayout.Label("No modes found: run Shutter Shift › 4. Build Battle Test Scene.", body);
                GUILayout.Space(12);
                if (GUILayout.Button("Start  (ENTER)", selected, GUILayout.Height(46))) startRequested = true;
                GUILayout.EndArea();
            }
            else if (phase == Phase.Fighting && encounter.State != null)
            {
                var st = encounter.State;
                var md = modes.Length > 0 ? modes[Mathf.Clamp(modeIndex, 0, modes.Length - 1)] : null;
                GUILayout.BeginArea(new Rect(16, 16, 520, 130), box);
                GUILayout.Label($"{(md ? md.displayName : "base")} · stage {st.Stage + 1}/{st.Config.stages} · moves in {st.StageTimeLeft:0.0}s", small);
                GUILayout.Label($"warnings {st.ShakesThisStage}/{st.ShakeTotal}{(st.FinalShaking ? " SHAKING" : "")} · {(st.Frozen ? "FROZEN " + st.FreezeLeft.ToString("0.0") + "s" : st.InCooldown ? "camera locked " + st.CooldownLeft.ToString("0.0") + "s" : "")}", small);
                GUILayout.Label($"knob {rig.Focus.Position[0]}/{rig.Focus.Steps}, {rig.Focus.Position[1]}/{rig.Focus.Steps} · focus {rig.Focus.Accuracy}% · ESC = menu", small);
                GUILayout.EndArea();
            }
            else if (phase == Phase.Result)
            {
                var r = new Rect(w / 2 - 430, h / 2 - 150, 860, 300);
                GUILayout.BeginArea(r, box);
                GUILayout.Label(result, body);
                GUILayout.Space(14);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Play again  (ENTER)", selected, GUILayout.Height(46))) startRequested = true;
                if (GUILayout.Button("Menu  (ESC)", button, GUILayout.Height(46))) backRequested = true;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            GUI.matrix = m;
        }

        // ---------- helpers (same staging as the story)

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

        void AllPuppetsOff()
        {
            foreach (var p in new[] { woman, boy, girl, greenKodama, ochreKodama, wraith })
                if (p) p.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (tunedGame) Destroy(tunedGame);
            if (tunedFight) Destroy(tunedFight);
        }
    }
}
