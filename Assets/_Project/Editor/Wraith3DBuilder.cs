using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShutterShift.Puppets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShutterShift.EditorTools
{
    /// <summary>
    /// The 3D boss wraith (Art/Models/Wraith/Wraith.fbx, from shutter_shift_puppets/blender/wraith_3d.blend).
    /// Builds Wraith3DPuppet.prefab: a normal <see cref="Puppet"/> (same tuning as the 2D WraithPuppet) whose body is the
    /// rigged mesh, posed by <see cref="PuppetBody3D"/>. Only the wraith boss fight uses it; every other puppet stays 2D.
    /// </summary>
    public static class Wraith3DBuilder
    {
        const string ModelDir = "Assets/_Project/Art/Models/Wraith";
        const string FbxPath = ModelDir + "/Wraith.fbx";
        const string TexDir = ModelDir + "/Textures";
        const string MatDir = ModelDir + "/Materials";
        const string ShaderName = "Shutter Shift/Puppet Card 3D";
        public const string PrefabPath = PuppetBuilder.PrefabDir + "/Wraith3DPuppet.prefab";
        const string Prefab2D = PuppetBuilder.PrefabDir + "/WraithPuppet.prefab";
        const string GameScene = "Assets/_Project/Scenes/Game.unity";
        static readonly string[] Expressions = { "neutral", "smile", "skull", "scream" };

        [MenuItem("Shutter Shift/3. Build 3D Wraith (boss fight)")]
        public static void BuildAndWire()
        {
            if (!BuildPrefab()) return;
            WireGameScene();
        }

        // ---------------- import

        static List<Material> PrepareImport()
        {
            Directory.CreateDirectory(MatDir);
            var shader = Shader.Find(ShaderName);
            if (shader == null) { Debug.LogError($"[Shutter Shift] Shader '{ShaderName}' not found"); return null; }

            var mats = new List<Material>();
            foreach (var file in Directory.GetFiles(TexDir, "*.png"))
            {
                string texPath = file.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti == null) continue;
                if (ti.textureType != TextureImporterType.Default || !ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
                {
                    ti.textureType = TextureImporterType.Default;
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.mipmapEnabled = true;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.SaveAndReimport();
                }
                string name = "M_" + Path.GetFileNameWithoutExtension(texPath);   // matches the Blender material names
                string matPath = $"{MatDir}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = shader;
                mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                EditorUtility.SetDirty(mat);
                mats.Add(mat);
            }
            AssetDatabase.SaveAssets();

            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (mi == null) { Debug.LogError($"[Shutter Shift] Missing {FbxPath}"); return null; }
            mi.animationType = ModelImporterAnimationType.None;   // bones are posed by PuppetBody3D, no Animator
            mi.importAnimation = false;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var m in mats) mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), m);
            mi.SaveAndReimport();
            return mats;
        }

        // ---------------- prefab

        static bool BuildPrefab()
        {
            if (PrepareImport() == null) return false;
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbx == null) { Debug.LogError($"[Shutter Shift] Could not load {FbxPath}"); return false; }

            var root = new GameObject("Wraith3DPuppet");
            root.AddComponent<SortingGroup>().sortingOrder = 0;
            var puppet = root.AddComponent<Puppet>();
            var tuning = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab2D)?.GetComponent<Puppet>();
            if (tuning != null) EditorUtility.CopySerialized(tuning, puppet);   // thresholds, heights, curves, motion
            else Debug.LogWarning("[Shutter Shift] WraithPuppet.prefab not found; 3D wraith uses Puppet defaults.");
            puppet.characterName = "Wraith3D";
            puppet.parts = new PuppetPart[0];
            puppet.expressionThresholds = new[] { 0f, 0.3f, 0.6f, 0.85f };

            var rig = new GameObject("Rig").transform;
            rig.SetParent(root.transform, false);
            puppet.rig = rig;

            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Body";
            model.transform.SetParent(rig, false);
            model.transform.localPosition = Vector3.zero;

            // face the camera (-z). Her hands are in front of her hips, so they tell us which way the import faces.
            var all = model.GetComponentsInChildren<Transform>(true);
            var hand = all.FirstOrDefault(t => t.name == "Hand.R");
            var hips = all.FirstOrDefault(t => t.name == "Hips");
            if (hand != null && hips != null && hand.position.z > hips.position.z)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            if (hand != null && hand.position.x > 0f)
                Debug.LogWarning("[Shutter Shift] 3D wraith: her right hand is on screen right; the import may be mirrored.");

            var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in smrs) { r.updateWhenOffscreen = true; r.sortingOrder = 0; }
            var heads = new List<Renderer>();
            foreach (var e in Expressions)
            {
                var h = smrs.FirstOrDefault(r => r.name.ToLowerInvariant().Contains("head_" + e));
                if (h != null) heads.Add(h);
                else Debug.LogWarning($"[Shutter Shift] 3D wraith: no head mesh for '{e}'");
            }
            for (int i = 0; i < heads.Count; i++) heads[i].enabled = i == 0;

            // measure the figure at rest (body + first head), in rig space, scale 1
            bool any = false;
            var b = new Bounds();
            var baked = new Mesh();
            foreach (var r in smrs)
            {
                if (!r.enabled) continue;
                r.BakeMesh(baked);
                var m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                foreach (var v in baked.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            Object.DestroyImmediate(baked);
            puppet.restHeight = any ? b.size.y : 1.9f;
            puppet.restCenter = any ? (Vector2)(b.center - rig.position) : new Vector2(0f, 0.95f);
            puppet.meshRenderers = smrs.Cast<Renderer>().ToArray();
            puppet.meshExpressionCount = heads.Count;

            var body = model.AddComponent<PuppetBody3D>();
            body.puppet = puppet;
            body.heads = heads.ToArray();

            Directory.CreateDirectory(PuppetBuilder.PrefabDir);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[Shutter Shift] Built {PrefabPath} (height {puppet.restHeight:0.00}, {heads.Count} faces, {smrs.Length} meshes)");
            return true;
        }

        // ---------------- scene

        /// <summary>Put an inactive 3D wraith under <paramref name="parent"/>. Null if the prefab hasn't been built.</summary>
        public static Puppet Instantiate3D(Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.SetActive(false);
            return go.GetComponent<Puppet>();
        }

        static void WireGameScene()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path != GameScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                active = EditorSceneManager.OpenScene(GameScene);
            }
            var story = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (story == null) { Debug.LogError("[Shutter Shift] No StoryDirector in Game.unity — run '2. Build Scenes' first."); return; }

            // the 2D wraith stays in the scene, unused and off
            var all = Object.FindObjectsByType<Puppet>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform parent = null;
            foreach (var p in all)
            {
                if (p.gameObject.name.StartsWith("WraithPuppet")) { parent = p.transform.parent; p.gameObject.SetActive(false); }
                if (p.gameObject.name.StartsWith("Wraith3DPuppet")) Object.DestroyImmediate(p.gameObject);
            }
            if (parent == null && story.woman != null) parent = story.woman.transform.parent;

            var wraith = Instantiate3D(parent);
            story.wraith = wraith;
            EditorUtility.SetDirty(story);
            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[Shutter Shift] Game.unity: the wraith boss fight now uses Wraith3DPuppet. Other fights unchanged.");
        }
    }
}
