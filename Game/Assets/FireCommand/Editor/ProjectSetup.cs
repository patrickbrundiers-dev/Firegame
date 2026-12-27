using System.IO;
using FireCommand.Bootstrap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FireCommand.Editor
{
    /// <summary>Richtet URP ein und erzeugt die Testszene. Vorhandene Dateien bleiben erhalten.</summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/FireCommand/Scenes/DistrictTest.unity";

        private const string SettingsFolder = "Assets/FireCommand/Settings";
        private const string PipelinePath = SettingsFolder + "/FireCommandURP.asset";
        private const string RendererPath = SettingsFolder + "/FireCommandRenderer.asset";
        private const string MaterialPath = SettingsFolder + "/Greybox.mat";

        [MenuItem("Fire Command/Projekt einrichten")]
        public static void Run()
        {
            Directory.CreateDirectory(SettingsFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();

            SetUpRenderPipeline();
            Material material = LoadOrCreateMaterial();
            if (!File.Exists(ScenePath))
                CreateScene(material);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Fire Command: Projekt eingerichtet.");
        }

        private static void SetUpRenderPipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }

        private static Material LoadOrCreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null)
                return material;

            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        private static void CreateScene(Material material)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera.main.farClipPlane = 600;

            var bootstrap = new SerializedObject(new GameObject("Testszene").AddComponent<DistrictTestScene>());
            bootstrap.FindProperty("sceneCamera").objectReferenceValue = Camera.main;
            bootstrap.FindProperty("baseMaterial").objectReferenceValue = material;
            bootstrap.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }
    }
}
