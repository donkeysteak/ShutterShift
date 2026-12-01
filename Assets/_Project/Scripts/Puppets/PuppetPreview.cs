using UnityEngine;

namespace ShutterShift.Puppets
{
    /// <summary>
    /// Test controls for the PuppetPreview scene (IMGUI, kept apart from game UI).
    /// Background, puppet, approach, expression, hand pose, reach, freeze / resume / reset, appearance switch.
    /// </summary>
    public class PuppetPreview : MonoBehaviour
    {
        public SpriteRenderer background;
        public Sprite[] backgrounds;
        public Puppet[] puppets;
        public AppearanceSwitch appearanceSwitch;
        [Tooltip("Pairs for the appearance switch, by puppet index: human, spirit.")]
        public Vector2Int[] switchPairs = { new Vector2Int(1, 3), new Vector2Int(2, 4), new Vector2Int(0, 5) };

        int bg, sel;
        float approach, reach = -1f;
        bool autoApproach;
        Vector2 scroll;

        void Start()
        {
            Select(0);
            if (background && backgrounds != null && backgrounds.Length > 0) background.sprite = backgrounds[0];
        }

        void Select(int i)
        {
            sel = Mathf.Clamp(i, 0, puppets.Length - 1);
            for (int k = 0; k < puppets.Length; k++) if (puppets[k]) puppets[k].gameObject.SetActive(k == sel);
            puppets[sel].ResetPuppet();
            approach = 0f;
            reach = -1f;
        }

        void Update()
        {
            var p = Current;
            if (p == null) return;
            if (autoApproach && !p.IsFrozen) approach = Mathf.Repeat(approach + Time.deltaTime / 12f, 1f);
            p.SetApproachProgress(approach);
        }

        Puppet Current => puppets != null && puppets.Length > 0 ? puppets[sel] : null;

        void OnGUI()
        {
            var p = Current;
            if (p == null) return;
            GUILayout.BeginArea(new Rect(10, 10, 300, Screen.height - 20), GUI.skin.box);
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("<b>Puppet preview</b>", new GUIStyle(GUI.skin.label) { richText = true });

            GUILayout.Label("Background");
            if (backgrounds != null && backgrounds.Length > 0)
            {
                string[] names = new string[backgrounds.Length];
                for (int i = 0; i < names.Length; i++) names[i] = backgrounds[i] ? backgrounds[i].name : "-";
                int nb = GUILayout.SelectionGrid(bg, names, 2);
                if (nb != bg) { bg = nb; background.sprite = backgrounds[bg]; }
            }

            GUILayout.Label("Puppet");
            string[] pn = new string[puppets.Length];
            for (int i = 0; i < pn.Length; i++) pn[i] = puppets[i] ? puppets[i].characterName : "-";
            int ns = GUILayout.SelectionGrid(sel, pn, 2);
            if (ns != sel) Select(ns);

            GUILayout.Label($"Approach {approach:0.00}");
            approach = GUILayout.HorizontalSlider(approach, 0f, 1f);
            autoApproach = GUILayout.Toggle(autoApproach, "Animate approach");

            GUILayout.Label($"Reach {(reach < 0 ? "auto" : reach.ToString("0.00"))}");
            float nr = GUILayout.HorizontalSlider(Mathf.Max(0, reach), 0f, 1f);
            if (!Mathf.Approximately(nr, Mathf.Max(0, reach))) { reach = nr; p.SetReach(reach); }
            if (GUILayout.Button("Reach: auto")) { reach = -1; p.SetReach(-1); }

            GUILayout.Label($"Expression {p.Expression} / {p.ExpressionCount - 1}{(p.autoExpression ? " (auto)" : "")}");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < p.ExpressionCount; i++) if (GUILayout.Button(i.ToString())) p.SetExpression(i);
            if (GUILayout.Button("auto")) p.SetAutoAppearance(true, p.autoHands);
            GUILayout.EndHorizontal();

            GUILayout.Label($"Hands {p.HandPose} / {p.HandPoseCount - 1}{(p.autoHands ? " (auto)" : "")}");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < p.HandPoseCount; i++) if (GUILayout.Button(i.ToString())) p.SetHandPose(i);
            if (GUILayout.Button("auto")) p.SetAutoAppearance(p.autoExpression, true);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(p.IsFrozen ? "Frozen" : "Freeze")) p.FreezePose();
            if (GUILayout.Button("Resume")) p.ResumeMotion();
            if (GUILayout.Button("Reset")) { p.ResetPuppet(); approach = 0; reach = -1; }
            GUILayout.EndHorizontal();
            p.tremble = GUILayout.Toggle(p.tremble > 0, "Tremble") ? 1f : 0f;

            foreach (var pair in switchPairs)
            {
                int other = pair.x == sel ? pair.y : pair.y == sel ? pair.x : -1;
                if (other < 0 || puppets[other] == null) continue;
                if (GUILayout.Button($"Switch to {puppets[other].characterName}") && appearanceSwitch)
                    StartCoroutine(Switch(sel, other));
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        System.Collections.IEnumerator Switch(int from, int to)
        {
            var a = puppets[from];
            var b = puppets[to];
            b.farAnchor = a.farAnchor; b.nearAnchor = a.nearAnchor;
            b.farHeight = a.farHeight; b.nearHeight = a.nearHeight;
            yield return appearanceSwitch.Play(a, b);
            sel = to;
        }
    }
}
