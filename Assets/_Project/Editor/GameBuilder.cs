using System.IO;
using ShutterShift.Puppets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShutterShift.EditorTools
{
    /// <summary>
    /// Builds the scenes from code so they can be regenerated: Game.unity (Chapter 1) and PuppetPreview.unity.
    /// Run "1. Build Puppets" first. Re-running overwrites the scenes (tuning lives in the Data/*.asset configs and prefabs).
    /// </summary>
    public static class GameBuilder
    {
        const string Root = "Assets/_Project";
        const string SceneDir = Root + "/Scenes";
        const string DataDir = Root + "/Data";
        const string BgDir = Root + "/Art/Backgrounds";
        const string CamDir = Root + "/Art/Camera";
        const string UiDir = Root + "/Art/UI";
        const string AudioDir = Root + "/Audio";
        const string ShaderDir = Root + "/Shaders";

        static readonly string[] PuppetOrder = { "Woman", "Boy", "Girl", "GreenKodama", "OchreKodama", "Wraith" };

        [MenuItem("Shutter Shift/2. Build Scenes (Game + Puppet Preview)")]
        public static void BuildScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            PrepareAssets();
            string game = BuildGameScene();
            string preview = BuildPreviewScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(game, true), new EditorBuildSettingsScene(preview, false) };
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(game);
            Debug.Log("[Shutter Shift] Built Game and PuppetPreview scenes. Press Play in Game.");
        }

        [MenuItem("Shutter Shift/Build Everything (puppets + scenes)")]
        public static void BuildEverything()
        {
            PuppetBuilder.BuildAll();
            BuildScenes();
        }

        [MenuItem("Shutter Shift/3. Assign Sounds (open scene)")]
        public static void AssignSoundsInOpenScene()
        {
            var sfx = Object.FindFirstObjectByType<Sfx>(FindObjectsInactive.Include);
            if (sfx == null) { Debug.LogWarning("[Shutter Shift] No Sfx in the open scene. Open Game.unity first."); return; }
            Undo.RecordObject(sfx, "Assign Sounds");
            AssignSounds(sfx);
            EditorUtility.SetDirty(sfx);
            EditorSceneManager.MarkSceneDirty(sfx.gameObject.scene);
            Debug.Log("[Shutter Shift] Sounds assigned. Save the scene to keep them.");
        }

        /// <summary>Recorded clips → Sfx slots. Empty slots fall back to the synthesised placeholders.</summary>
        static void AssignSounds(Sfx sfx)
        {
            AudioClip Clip(string path)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/" + path);
                if (c == null) Debug.LogWarning($"[Shutter Shift] Missing sound: {AudioDir}/{path}");
                return c;
            }
            sfx.scream = null;   // Ore's recording retired 2026-11-26; drop a new scream here if wanted
            sfx.shutter = Clip("SFX/shutter.wav");
            sfx.hit = Clip("SFX/ghost_hit.mp3");
            sfx.critHit = Clip("SFX/crit_hit.wav");
            sfx.hitVoice = Clip("SFX/grudge_hit.wav");
            sfx.miss = Clip("SFX/grudge_miss.wav");
            sfx.shove = Clip("SFX/camera_knockdown.mp3");
            sfx.heart = Clip("SFX/heartbeat.wav");
            sfx.failed = Clip("SFX/failed.wav");
            sfx.failedCroak = Clip("SFX/grudge_croak.mp3");
            sfx.exorcised = Clip("Music/exorcised_screen.mp3");

            // story cues: drop a file with this name (.wav / .mp3 / .ogg) into Audio/SFX and run menu 3
            AudioClip Optional(string name)
            {
                foreach (var ext in new[] { ".wav", ".mp3", ".ogg" })
                {
                    var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/SFX/{name}{ext}");
                    if (c != null) return c;
                }
                return null;
            }
            sfx.kidsLaugh = Optional("kids_laugh");
            sfx.ladyLaugh = Optional("lady_laugh");
            sfx.ladyScream = Optional("lady_scream");

            // per-ghost hit voices (empty = the grudge voice above)
            var kodama = AssetDatabase.LoadAssetAtPath<EncounterConfig>(DataDir + "/Encounter_Kodama.asset");
            if (kodama != null)
            {
                kodama.hitVoice = Clip("SFX/kodama_hit.wav");
                kodama.appearVoice = Clip("SFX/kodama_appear.wav");
                EditorUtility.SetDirty(kodama);
                AssetDatabase.SaveAssetIfDirty(kodama);
            }
        }

        // ---------------- assets

        static void PrepareAssets()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(UiDir);
            SpriteImport(BgDir + "/forest_morning_1920x1080.png", 100);
            SpriteImport(BgDir + "/forest_night_1920x1080.png", 100);
            foreach (var f in new[] { "cam_body2.png", "cam_knobA.png", "cam_knobB.png", "cam_shutter.png" }) SpriteImport($"{CamDir}/{f}", 100);
            string white = UiDir + "/white.png";
            if (!File.Exists(white))
            {
                var tex = new Texture2D(8, 8);
                var px = new Color32[64];
                for (int i = 0; i < 64; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                File.WriteAllBytes(white, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(white);
            }
            SpriteImport(white, 100);
            string vfMat = ShaderDir + "/Viewfinder.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(vfMat) == null)
                AssetDatabase.CreateAsset(new Material(Shader.Find("Shutter Shift/Viewfinder")), vfMat);
            PuppetBuilder.EnsureMaterial();

            Asset<GameConfig>(DataDir + "/GameConfig.asset", _ => { });
            Asset<EncounterConfig>(DataDir + "/Encounter_Kodama.asset", e => e.hp = 3);
            Asset<EncounterConfig>(DataDir + "/Encounter_Wraith.asset", e => e.hp = 6);   // D-027
            AssetDatabase.SaveAssets();
        }

        static T Asset<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;   // keep existing tuning
            a = ScriptableObject.CreateInstance<T>();
            init(a);
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static void SpriteImport(string path, float ppu)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning($"[Shutter Shift] Missing {path}"); return; }
            bool dirty = ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single
                         || !Mathf.Approximately(ti.spritePixelsPerUnit, ppu) || ti.mipmapEnabled;
            if (!dirty) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        // ---------------- game scene

        static string BuildGameScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(DataDir + "/GameConfig.asset");

            // world (shaken as a whole so both cameras see the shake)
            var world = new GameObject("World").transform;
            var cam = MakeWorldCamera("Main Camera", 0);
            cam.tag = "MainCamera";
            cam.gameObject.AddComponent<AudioListener>();
            var bg = MakeBackground(world, LoadSprite(BgDir + "/forest_night_1920x1080.png"));

            var ghosts = new GameObject("Puppets").transform;
            ghosts.SetParent(world, false);
            var appearance = ghosts.gameObject.AddComponent<AppearanceSwitch>();
            var puppets = InstantiatePuppets(ghosts);

            var lens = MakeWorldCamera("Lens Camera", -1);
            lens.transform.position = new Vector3(-1.05f, -0.6f, -10f);

            // UI
            var canvas = MakeCanvas();
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var font = LegacyFont();

            var systems = new GameObject("Systems");
            var sfx = systems.AddComponent<Sfx>();
            AssignSounds(sfx);
            var musicSrc = systems.AddComponent<AudioSource>();
            musicSrc.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + "/Music/sub_clair-suspense-628719.mp3");
            musicSrc.loop = true;
            musicSrc.playOnAwake = false;
            musicSrc.volume = 0.55f;
            sfx.music = musicSrc;

            // camera body
            var bodyRoot = Rect("CameraBody", canvas.transform, new Vector2(1825, 941));
            bodyRoot.localScale = Vector3.one * 0.97f;
            var swayRt = Rect("Sway", bodyRoot, new Vector2(1825, 941));
            var lcd = Rect("LCD", swayRt, new Vector2(966, 524));
            TopLeft(lcd, 436, 360, 966, 524);
            var raw = lcd.gameObject.AddComponent<RawImage>();
            raw.material = AssetDatabase.LoadAssetAtPath<Material>(ShaderDir + "/Viewfinder.mat");
            raw.raycastTarget = false;
            // body art is 1945 wide: 60 px wider each side than the layout space, so the side walls wrap the knob mounts
            var bodyImg = Img(Rect("Body", swayRt, new Vector2(1945, 941)), LoadSprite(CamDir + "/cam_body2.png"));
            var outcome = Txt(Rect("Outcome", lcd, new Vector2(900, 140)), font, 84, TextAnchor.MiddleCenter, Color.white);
            AddOutline(outcome);
            var meter = Txt(Rect("FocusMeter", lcd, new Vector2(900, 60)), font, 34, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.6f));
            ((RectTransform)meter.transform).anchoredPosition = new Vector2(0, -215);
            AddOutline(meter);

            var knobA = MakeKnob(swayRt, "KnobA", LoadSprite(CamDir + "/cam_knobA.png"), 52, 512, 216, 0);
            var knobB = MakeKnob(swayRt, "KnobB", LoadSprite(CamDir + "/cam_knobB.png"), 1564, 525, 202, 1);
            var shutterRt = Rect("Shutter", swayRt, new Vector2(188, 98));
            TopLeft(shutterRt, 1241, 98, 188, 98);
            Img(shutterRt, LoadSprite(CamDir + "/cam_shutter.png"));

            var rig = systems.AddComponent<CameraRig>();
            rig.config = gameCfg;
            rig.body = bodyRoot;
            rig.sway = swayRt;
            rig.shutter = shutterRt;
            rig.knobs = new[] { knobA, knobB };
            rig.raisedPosition = new Vector2(0, 10);
            rig.loweredPosition = new Vector2(0, -1000);
            knobA.rig = knobB.rig = rig;

            var vf = systems.AddComponent<Viewfinder>();
            vf.rig = rig;
            vf.worldCamera = cam;
            vf.lensCamera = lens;
            vf.lcd = raw;
            rig.viewfinder = vf;

            // overlays (back → front)
            var hud = systems.AddComponent<Hud>();
            hud.shakeTarget = world;
            hud.outcome = outcome;
            hud.focusMeter = meter;
            hud.raisePrompt = Txt(Rect("RaisePrompt", canvas.transform, new Vector2(1800, 80)), font, 38, TextAnchor.MiddleCenter, new Color(1f, 0.89f, 0.76f));
            ((RectTransform)hud.raisePrompt.transform).anchoredPosition = new Vector2(0, -165);
            AddOutline(hud.raisePrompt);
            hud.hint = Txt(Rect("Hint", canvas.transform, new Vector2(1800, 120)), font, 32, TextAnchor.MiddleCenter, Color.white);
            ((RectTransform)hud.hint.transform).anchoredPosition = new Vector2(0, 420);
            AddOutline(hud.hint);

            var hpRt = Rect("GhostHP", canvas.transform, new Vector2(600, 18));
            hpRt.anchoredPosition = new Vector2(0, 505);
            hud.hpGroup = hpRt.gameObject.AddComponent<CanvasGroup>();
            Img(hpRt, LoadSprite(UiDir + "/white.png")).color = new Color(0, 0, 0, 0.6f);
            var fill = Img(Rect("Fill", hpRt, new Vector2(596, 14)), LoadSprite(UiDir + "/white.png"));
            fill.color = new Color(0.75f, 0.12f, 0.12f, 0.9f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            hud.hpFill = fill;

            hud.attackFx = FullImage(canvas.transform, "AttackFx", new Color(0.55f, 0f, 0f, 0f));
            hud.flash = FullImage(canvas.transform, "Flash", new Color(1f, 1f, 1f, 0f));

            var take = FullImage(canvas.transform, "Takeover", Color.black);
            hud.takeover = take.gameObject.AddComponent<CanvasGroup>();
            hud.takeoverText = Txt(Stretch(Rect("Text", take.transform, Vector2.zero)), font, 72, TextAnchor.MiddleCenter, new Color(0.91f, 0.14f, 0.11f));

            var lineBox = Rect("Line", canvas.transform, new Vector2(1500, 200));
            lineBox.anchoredPosition = new Vector2(0, -400);
            Img(lineBox, LoadSprite(UiDir + "/white.png")).color = new Color(0, 0, 0, 0.75f);
            hud.line = lineBox.gameObject.AddComponent<CanvasGroup>();
            hud.lineText = Txt(Stretch(Rect("Text", lineBox, Vector2.zero), 40), font, 38, TextAnchor.MiddleCenter, Color.white);

            var fade = FullImage(canvas.transform, "Fade", Color.black);
            hud.fade = fade.gameObject.AddComponent<CanvasGroup>();

            var card = FullImage(canvas.transform, "Card", Color.black);
            hud.card = card.gameObject.AddComponent<CanvasGroup>();
            hud.cardText = Txt(Stretch(Rect("Text", card.transform, Vector2.zero), 260), font, 42, TextAnchor.MiddleCenter, new Color(0.85f, 0.86f, 0.89f));
            hud.cardContinue = Txt(Rect("Continue", card.transform, new Vector2(800, 60)), font, 26, TextAnchor.MiddleCenter, new Color(0.49f, 0.51f, 0.55f));
            hud.cardContinue.text = "click to continue";
            ((RectTransform)hud.cardContinue.transform).anchoredPosition = new Vector2(0, -470);

            var end = FullImage(canvas.transform, "End", new Color(0, 0, 0, 0.85f));
            hud.end = end.gameObject.AddComponent<CanvasGroup>();
            hud.endTitle = Txt(Rect("Title", end.transform, new Vector2(1600, 140)), font, 90, TextAnchor.MiddleCenter, Hud.MissColor);
            ((RectTransform)hud.endTitle.transform).anchoredPosition = new Vector2(0, 80);
            hud.endBody = Txt(Rect("Body", end.transform, new Vector2(1600, 80)), font, 34, TextAnchor.MiddleCenter, Color.white);
            ((RectTransform)hud.endBody.transform).anchoredPosition = new Vector2(0, -60);

            appearance.screenFlash = null;

            var enc = systems.AddComponent<Encounter>();
            enc.game = gameCfg;
            enc.rig = rig;
            enc.viewfinder = vf;
            enc.hud = hud;

            var story = systems.AddComponent<StoryDirector>();
            story.game = gameCfg;
            story.rig = rig;
            story.viewfinder = vf;
            story.hud = hud;
            story.encounter = enc;
            story.appearanceSwitch = appearance;
            story.background = bg;
            story.morning = LoadSprite(BgDir + "/forest_morning_1920x1080.png");
            story.night = LoadSprite(BgDir + "/forest_night_1920x1080.png");
            story.woman = puppets[0]; story.boy = puppets[1]; story.girl = puppets[2];
            story.greenKodama = puppets[3]; story.ochreKodama = puppets[4]; story.wraith = puppets[5];
            story.kodamaFight = AssetDatabase.LoadAssetAtPath<EncounterConfig>(DataDir + "/Encounter_Kodama.asset");
            story.wraithFight = AssetDatabase.LoadAssetAtPath<EncounterConfig>(DataDir + "/Encounter_Wraith.asset");

            foreach (var p in puppets) if (p) p.gameObject.SetActive(false);

            string path = SceneDir + "/Game.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ---------------- preview scene

        static string BuildPreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = MakeWorldCamera("Main Camera", 0);
            cam.tag = "MainCamera";
            var world = new GameObject("World").transform;
            var bg = MakeBackground(world, LoadSprite(BgDir + "/forest_morning_1920x1080.png"));
            var root = new GameObject("Puppets").transform;
            root.SetParent(world, false);
            var sw = root.gameObject.AddComponent<AppearanceSwitch>();
            var puppets = InstantiatePuppets(root);
            foreach (var p in puppets)
            {
                if (!p) continue;
                p.farAnchor = new Vector2(0f, -0.8f);
                p.nearAnchor = new Vector2(0f, -0.4f);
                p.farHeight = 3f;
                p.nearHeight = 9.5f;
            }
            var preview = new GameObject("PuppetPreview (test controls)").AddComponent<PuppetPreview>();
            preview.background = bg;
            preview.backgrounds = new[] { LoadSprite(BgDir + "/forest_morning_1920x1080.png"), LoadSprite(BgDir + "/forest_night_1920x1080.png") };
            preview.puppets = puppets;
            preview.appearanceSwitch = sw;
            string path = SceneDir + "/PuppetPreview.unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        // ---------------- helpers

        static Puppet[] InstantiatePuppets(Transform parent)
        {
            var list = new Puppet[PuppetOrder.Length];
            for (int i = 0; i < PuppetOrder.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PuppetBuilder.PrefabDir}/{PuppetOrder[i]}Puppet.prefab");
                if (prefab == null) { Debug.LogError($"[Shutter Shift] Missing prefab {PuppetOrder[i]}Puppet — run '1. Build Puppets' first."); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                list[i] = go.GetComponent<Puppet>();
            }
            return list;
        }

        static Camera MakeWorldCamera(string name, int depth)
        {
            var go = new GameObject(name);
            var c = go.AddComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = 5.4f;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.black;
            c.depth = depth;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 100f;
            go.transform.position = new Vector3(0, 0, -10);
            return c;
        }

        static SpriteRenderer MakeBackground(Transform parent, Sprite s)
        {
            var go = new GameObject("Background");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = -100;
            return sr;
        }

        static Canvas MakeCanvas()
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var cs = go.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);
            cs.matchWidthOrHeight = 0.5f;
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // nothing cut off on phones
            return c;
        }

        static Font LegacyFont() => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        static RectTransform Rect(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        static RectTransform Stretch(RectTransform rt, float margin = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(margin, margin * 0.5f);
            rt.offsetMax = new Vector2(-margin, -margin * 0.5f);
            return rt;
        }

        /// <summary>Place a child by its top-left corner in the camera body's pixel space (y down).</summary>
        static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w / 2, -(y + h / 2));
        }

        static Image Img(RectTransform rt, Sprite s)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.raycastTarget = false;
            return img;
        }

        static Image FullImage(Transform parent, string name, Color c)
        {
            var rt = Stretch(Rect(name, parent, Vector2.zero));
            var img = Img(rt, LoadSprite(UiDir + "/white.png"));
            img.color = c;
            return img;
        }

        static Text Txt(RectTransform rt, Font f, int size, TextAnchor anchor, Color c)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = f;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = c;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0, 0, 0, 0.85f);
            o.effectDistance = new Vector2(2, -2);
        }

        static KnobView MakeKnob(Transform parent, string name, Sprite s, float x, float y, float size, int index)
        {
            var rt = Rect(name, parent, new Vector2(size, size));
            TopLeft(rt, x, y, size, size);
            var hit = rt.gameObject.AddComponent<Image>();   // invisible hit area (doesn't rotate)
            hit.sprite = LoadSprite(UiDir + "/white.png");
            hit.color = new Color(1, 1, 1, 0);
            hit.raycastTarget = true;
            var face = Rect("Face", rt, new Vector2(size, size));
            Img(face, s);
            var k = rt.gameObject.AddComponent<KnobView>();
            k.index = index;
            k.face = face;
            return k;
        }
    }
}
