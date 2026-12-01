using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShutterShift.EditorTools
{
    /// <summary>
    /// Battle test scene (D-026): a copy of Game.unity with the StoryDirector swapped for a <see cref="BattleDirector"/>,
    /// so any fight can be played with any <see cref="GameMode"/> without the story. Re-run after changing Game.unity.
    /// Also makes the three starting modes in Data/Modes (existing ones are kept, so your tuning survives).
    /// </summary>
    public static class BattleSceneBuilder
    {
        const string GameScene = "Assets/_Project/Scenes/Game.unity";
        const string BattleScene = "Assets/_Project/Scenes/BattleTest.unity";
        const string ModeDir = "Assets/_Project/Data/Modes";

        [MenuItem("Shutter Shift/4. Build Battle Test Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var modes = EnsureModes();

            var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
            var story = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (story == null) { Debug.LogError("[Shutter Shift] No StoryDirector in Game.unity — run '2. Build Scenes' first."); return; }

            var b = story.gameObject.AddComponent<BattleDirector>();
            b.game = story.game; b.rig = story.rig; b.viewfinder = story.viewfinder; b.hud = story.hud;
            b.encounter = story.encounter; b.appearanceSwitch = story.appearanceSwitch;
            b.background = story.background; b.night = story.night;
            b.woman = story.woman; b.boy = story.boy; b.girl = story.girl;
            b.greenKodama = story.greenKodama; b.ochreKodama = story.ochreKodama; b.wraith = story.wraith;
            b.kodamaFight = story.kodamaFight; b.wraithFight = story.wraithFight;
            b.nightBoy = story.nightBoy; b.nightGirl = story.nightGirl; b.nightWoman = story.nightWoman;
            b.nightAim = story.nightAim; b.nearAnchor = story.nearAnchor;
            b.modes = modes;
            Object.DestroyImmediate(story);

            // save as a separate scene; Game.unity on disk is untouched
            EditorSceneManager.SaveScene(scene, BattleScene, true);
            var list = EditorBuildSettings.scenes.ToList();
            if (!list.Any(s => s.path == BattleScene))
            {
                list.Add(new EditorBuildSettingsScene(BattleScene, false));
                EditorBuildSettings.scenes = list.ToArray();
            }
            EditorSceneManager.OpenScene(BattleScene, OpenSceneMode.Single);
            Debug.Log($"[Shutter Shift] Built {BattleScene} with {modes.Length} modes. Press Play.");
        }

        static GameMode[] EnsureModes()
        {
            Directory.CreateDirectory(ModeDir);
            Make("Mode_1_Standard", m =>
            {
                m.displayName = "Standard";
                m.description = "The new base rules: 20-click knobs; she shakes 1-2-3 times, screams, then moves a stage.";
                m.knobSteps = 20; m.tolerance = 0.3f; m.startFocus = 60; m.holdSweep = 0.18f;
                m.approachSpeed = 1f; m.freezeScale = 1f; m.missCooldown = 3f; m.attackCooldown = 2.5f; m.shotDebounce = 0.6f;
            });
            Make("Mode_2_FastShutter", m =>
            {
                m.displayName = "Fast shutter";
                m.description = "She comes 35% faster and freezes are shorter, but the camera recovers fast and the knobs are chunky (12 clicks).";
                m.knobSteps = 12; m.tolerance = 0.34f; m.startFocus = 50; m.holdSweep = 0.18f;
                m.approachSpeed = 1.35f; m.freezeScale = 0.75f; m.missCooldown = 1.5f; m.attackCooldown = 1.8f; m.shotDebounce = 0.3f;
            });
            Make("Mode_3_Precise", m =>
            {
                m.displayName = "Slow and precise";
                m.description = "More time and longer freezes, but finer knobs (30 clicks), less slack and a longer lock after a miss.";
                m.knobSteps = 30; m.tolerance = 0.28f; m.startFocus = 50; m.holdSweep = 0.18f;
                m.approachSpeed = 0.8f; m.freezeScale = 1.25f; m.missCooldown = 3.5f; m.attackCooldown = 2.5f; m.shotDebounce = 0.6f;
            });
            AssetDatabase.SaveAssets();
            return AssetDatabase.FindAssets("t:GameMode", new[] { ModeDir })
                .Select(g => AssetDatabase.LoadAssetAtPath<GameMode>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).OrderBy(m => m.name).ToArray();
        }

        static void Make(string file, System.Action<GameMode> init)
        {
            string path = $"{ModeDir}/{file}.asset";
            if (AssetDatabase.LoadAssetAtPath<GameMode>(path) != null) return;   // keep existing tuning
            var m = ScriptableObject.CreateInstance<GameMode>();
            init(m);
            AssetDatabase.CreateAsset(m, path);
        }
    }
}
