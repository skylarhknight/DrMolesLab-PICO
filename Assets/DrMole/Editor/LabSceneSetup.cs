using System.IO;
using DrMole.App;
using DrMole.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Editor
{
    // Creates the lab theme materials and wires the composition root into LabMain.
    // Idempotent; safe to re-run. Batch: -executeMethod DrMole.Editor.LabSceneSetup.Apply
    public static class LabSceneSetup
    {
        const string ScenePath = "Assets/Scenes/LabMain.unity";
        const string ArtDir = "Assets/DrMole/Art";
        const string ThemePath = ArtDir + "/LabTheme.asset";
        const string BootstrapName = "[DrMole] Bootstrap";

        [MenuItem("DrMole/Setup Lab Scene")]
        public static void Apply()
        {
            // Open first: OpenScene unloads unreferenced assets, which would destroy a theme loaded earlier.
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var theme = EnsureTheme();

            var placeholder = GameObject.Find("Atom_Placeholder");
            if (placeholder != null) Object.DestroyImmediate(placeholder);

            var bootstrap = GameObject.Find(BootstrapName);
            if (bootstrap == null) bootstrap = new GameObject(BootstrapName);
            var component = bootstrap.GetComponent<LabBootstrap>() ?? bootstrap.AddComponent<LabBootstrap>();
            component.Theme = theme;
            EditorUtility.SetDirty(component);
            if (component.Theme == null) throw new System.InvalidOperationException("Theme assignment failed.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[DrMole] Lab scene set up: " + ScenePath);
        }

        static LabTheme EnsureTheme()
        {
            Directory.CreateDirectory(ArtDir);
            var theme = AssetDatabase.LoadAssetAtPath<LabTheme>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<LabTheme>();
                AssetDatabase.CreateAsset(theme, ThemePath);
            }

            // Restrained enamel, glass and warm trim (EXPERIENCE <visual_direction>). Colors plus labels, never color alone.
            theme.atomH = Lit("AtomH", new Color(0.95f, 0.95f, 0.93f), 0.6f);
            theme.atomC = Lit("AtomC", new Color(0.18f, 0.18f, 0.2f), 0.6f);
            theme.atomO = Lit("AtomO", new Color(0.85f, 0.16f, 0.14f), 0.6f);
            theme.bond = Lit("Bond", new Color(0.75f, 0.75f, 0.72f), 0.5f);
            theme.ghostBond = Transparent("GhostBond", new Color(0.3f, 0.9f, 1f, 0.5f));
            theme.detachHighlight = Lit("DetachHighlight", new Color(1f, 0.55f, 0.1f), 0.3f);
            theme.hover = Lit("Hover", new Color(0.35f, 0.75f, 0.75f), 0.4f);
            theme.bench = Lit("Bench", new Color(0.42f, 0.27f, 0.16f), 0.35f);
            theme.trim = Lit("Trim", new Color(0.78f, 0.6f, 0.3f), 0.7f, 0.8f);
            theme.enamel = Lit("Enamel", new Color(0.12f, 0.2f, 0.28f), 0.55f);
            theme.button = Lit("Button", new Color(0.12f, 0.5f, 0.5f), 0.45f);
            theme.glass = Transparent("Glass", new Color(0.75f, 0.9f, 1f, 0.15f));
            theme.liquid = Transparent("Liquid", new Color(0.25f, 0.55f, 0.95f, 0.45f));
            theme.lensMask = Custom("LensMask", "DrMole/LensMask", "_Tint", new Color(0.6f, 0.85f, 1f, 0.08f));
            theme.revealO = Custom("RevealO", "DrMole/LensReveal", "_Color", new Color(0.9f, 0.2f, 0.18f));
            theme.revealH = Custom("RevealH", "DrMole/LensReveal", "_Color", new Color(0.95f, 0.95f, 0.95f));
            theme.revealBond = Custom("RevealBond", "DrMole/LensReveal", "_Color", new Color(0.7f, 0.7f, 0.7f));
            theme.revealHighlight = Custom("RevealHighlight", "DrMole/LensReveal", "_Color", new Color(1f, 0.8f, 0.2f));
            theme.revealHighlight.SetFloat("_Emission", 0.6f);
            theme.tether = Unlit("Tether", new Color(1f, 0.85f, 0.4f));
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        static Material Load(string name, string shaderName)
        {
            var path = $"{ArtDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.InvalidOperationException("Shader not found: " + shaderName);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            return mat;
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0f)
        {
            var mat = Load(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Transparent(string name, Color color)
        {
            var mat = Load(name, "Universal Render Pipeline/Lit");
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.9f);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Unlit(string name, Color color)
        {
            var mat = Load(name, "Universal Render Pipeline/Unlit");
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Custom(string name, string shader, string colorProperty, Color color)
        {
            var mat = Load(name, shader);
            mat.SetColor(colorProperty, color);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
