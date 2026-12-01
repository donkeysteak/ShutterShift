using System;
using System.Collections.Generic;
using System.IO;
using ShutterShift.Puppets;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShutterShift.EditorTools
{
    /// <summary>
    /// Repeatable puppet setup (UNITY_PUPPET_PROMPT.md):
    /// Art/Puppets/puppet_manifest.json (written by Art/Puppets/_Tools~/build_puppets.py from the source sheets)
    /// → sprite import settings with per-sprite pivots → six prefabs in Prefabs/Puppets.
    /// Re-run after re-slicing; prefabs are overwritten.
    /// </summary>
    public static class PuppetBuilder
    {
        public const string PuppetArt = "Assets/_Project/Art/Puppets";
        public const string PrefabDir = "Assets/_Project/Prefabs/Puppets";
        public const string MaterialPath = "Assets/_Project/Art/Puppets/PuppetSprite.mat";

        [Serializable] class ManifestJ { public int ppu = 100; public CharacterJ[] characters; }
        [Serializable] class CharacterJ { public string name; public string sheet; public PartJ[] parts; }
        [Serializable] class PartJ
        {
            public string name, parent, group;
            public float[] localPosition;
            public float localRotation;
            public int order, side, sway;
            public VariantJ[] variants;
        }
        [Serializable] class VariantJ
        {
            public string name, file;
            public float[] pivot, offset;
            public int[] size;
            public float rotation, scale = 1f;
            public bool hideParent, upright, anchorParent;
            public int sortingOrder;
        }

        [MenuItem("Shutter Shift/1. Build Puppets (import + prefabs)")]
        public static void BuildAll()
        {
            var manifest = LoadManifest();
            if (manifest == null) return;
            ImportSprites(manifest);
            var mat = EnsureMaterial();
            Directory.CreateDirectory(PrefabDir);
            foreach (var c in manifest.characters) BuildPrefab(c, mat);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Shutter Shift] Built {manifest.characters.Length} puppet prefabs in {PrefabDir}");
        }

        static ManifestJ LoadManifest()
        {
            string path = Path.Combine(PuppetArt, "puppet_manifest.json");
            if (!File.Exists(path)) { Debug.LogError($"[Shutter Shift] Missing {path}"); return null; }
            var m = JsonUtility.FromJson<ManifestJ>(File.ReadAllText(path));
            if (m?.characters == null || m.characters.Length == 0) { Debug.LogError("[Shutter Shift] Manifest has no characters"); return null; }
            return m;
        }

        static void ImportSprites(ManifestJ m)
        {
            try
            {
                AssetDatabase.StartAssetEditing();
                foreach (var c in m.characters)
                foreach (var p in c.parts)
                foreach (var v in p.variants)
                {
                    if (string.IsNullOrEmpty(v.file)) continue;   // empty variant (e.g. wraith 'small' hand)
                    string path = $"{PuppetArt}/{v.file}";
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) { Debug.LogWarning($"[Shutter Shift] Missing sprite {path}"); continue; }
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = m.ppu;
                    ti.mipmapEnabled = false;
                    ti.alphaIsTransparency = true;
                    ti.filterMode = FilterMode.Bilinear;
                    ti.textureCompression = TextureImporterCompression.CompressedHQ;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    var s = new TextureImporterSettings();
                    ti.ReadTextureSettings(s);
                    s.spriteMeshType = SpriteMeshType.FullRect;
                    s.spriteAlignment = (int)SpriteAlignment.Custom;
                    s.spritePivot = new Vector2(v.pivot[0], v.pivot[1]);
                    s.spriteExtrude = 1;
                    ti.SetTextureSettings(s);
                    ti.SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.Refresh();
        }

        public static Material EnsureMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat != null) return mat;
            var shader = Shader.Find("Shutter Shift/Puppet Sprite");
            if (shader == null) { Debug.LogError("[Shutter Shift] Shader 'Shutter Shift/Puppet Sprite' not found"); return null; }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
            return mat;
        }

        static void BuildPrefab(CharacterJ c, Material mat)
        {
            var root = new GameObject($"{c.name}Puppet");
            var sg = root.AddComponent<SortingGroup>();
            sg.sortingOrder = 0;
            var puppet = root.AddComponent<Puppet>();
            puppet.characterName = c.name;
            var rig = new GameObject("Rig").transform;
            rig.SetParent(root.transform, false);
            puppet.rig = rig;

            var joints = new Dictionary<string, PuppetPart>();
            var list = new List<PuppetPart>();
            foreach (var p in c.parts)
            {
                var go = new GameObject(p.name);
                var part = go.AddComponent<PuppetPart>();
                part.partName = p.name;
                part.group = p.group ?? "";
                part.side = p.side;
                part.sway = p.sway;
                var art = new GameObject("Art");
                art.transform.SetParent(go.transform, false);
                var sr = art.AddComponent<SpriteRenderer>();
                sr.sortingOrder = p.order;
                part.baseOrder = p.order;
                if (mat) sr.sharedMaterial = mat;
                part.art = sr;
                var vs = new List<PuppetVariant>();
                foreach (var v in p.variants)
                {
                    bool empty = string.IsNullOrEmpty(v.file);
                    var sprite = empty ? null : AssetDatabase.LoadAssetAtPath<Sprite>($"{PuppetArt}/{v.file}");
                    if (sprite == null && !empty) Debug.LogWarning($"[Shutter Shift] {c.name}/{p.name}: no sprite for {v.file}");
                    vs.Add(new PuppetVariant
                    {
                        name = v.name,
                        sprite = sprite,
                        offset = v.offset != null && v.offset.Length >= 2 ? new Vector2(v.offset[0], v.offset[1]) : Vector2.zero,
                        rotation = v.rotation,
                        scale = v.scale <= 0f ? 1f : v.scale,
                        hideParent = v.hideParent,
                        upright = v.upright,
                        anchorToParent = v.anchorParent,
                        sortingOrder = v.sortingOrder
                    });
                }
                part.variants = vs.ToArray();
                joints[p.name] = part;
                list.Add(part);
            }

            foreach (var p in c.parts)
            {
                var part = joints[p.name];
                Transform parent = string.IsNullOrEmpty(p.parent) ? rig : joints.TryGetValue(p.parent, out var pp) ? pp.transform : rig;
                part.transform.SetParent(parent, false);
            }
            foreach (var p in c.parts)
            {
                var part = joints[p.name];
                part.transform.localPosition = new Vector3(p.localPosition[0], p.localPosition[1], 0f);
                part.transform.localRotation = Quaternion.Euler(0f, 0f, p.localRotation);
                part.CaptureRest();
                part.SetVariant(0);
            }
            puppet.parts = list.ToArray();

            // measure at rest, scale 1
            bool any = false;
            var b = new Bounds();
            foreach (var part in list)
            {
                if (part.art == null || part.art.sprite == null) continue;
                if (!any) { b = part.art.bounds; any = true; } else b.Encapsulate(part.art.bounds);
            }
            puppet.restHeight = any ? b.size.y : 5f;
            puppet.restCenter = any ? (Vector2)(b.center - rig.position) : Vector2.zero;
            ApplyCharacterDefaults(puppet, c.name);

            string prefabPath = $"{PrefabDir}/{c.name}Puppet.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        /// <summary>Starting values for thresholds and motion. Tune on the prefabs; re-running the builder resets them.</summary>
        static void ApplyCharacterDefaults(Puppet p, string name)
        {
            switch (name)
            {
                case "Boy":
                case "Girl":
                    p.expressionThresholds = new[] { 0f, 0.5f, 0.8f };
                    p.handThresholds = new[] { 0f, 0.6f };
                    p.reachCurve = AnimationCurve.Constant(0, 1, 0);
                    p.reachUpperArm = 60f; p.reachForearm = 20f;
                    p.bobAmplitude = 0.04f; p.armSwing = 3f; p.swayDegrees = 0f;
                    break;
                case "GreenKodama":
                case "OchreKodama":
                    p.expressionThresholds = new[] { 0f, 0.2f, 0.5f, 0.78f };
                    p.handThresholds = new[] { 0f, 0.5f };
                    p.reachUpperArm = 85f; p.reachForearm = 25f;
                    p.bobAmplitude = 0.07f; p.armSwing = 5f; p.swayDegrees = 6f;
                    break;
                case "Woman":
                    p.expressionThresholds = new[] { 0f, 0.4f, 0.7f, 0.9f };
                    p.handThresholds = new[] { 0f, 0.6f };
                    p.reachCurve = AnimationCurve.Constant(0, 1, 0);
                    p.reachUpperArm = 70f; p.reachForearm = 20f;
                    p.bobAmplitude = 0.03f; p.armSwing = 2.5f; p.swayDegrees = 4f;
                    break;
                case "Wraith":
                    p.expressionThresholds = new[] { 0f, 0.3f, 0.6f, 0.85f };
                    // small forearm hand until she's close; then the big atlas hands loom (foreshortening)
                    p.handThresholds = new[] { 0f, 0.6f, 0.75f, 0.87f, 0.95f };
                    p.reachUpperArm = 95f; p.reachForearm = 25f;
                    p.bobAmplitude = 0.1f; p.bobSpeed = 0.9f; p.armSwing = 5f; p.swayDegrees = 7f; p.swaySpeed = 1.3f;
                    break;
            }
        }
    }
}
