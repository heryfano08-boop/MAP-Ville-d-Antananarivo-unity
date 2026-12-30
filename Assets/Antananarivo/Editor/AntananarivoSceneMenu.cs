using Antananarivo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AntananarivoEditor
{
    public static class AntananarivoSceneMenu
    {
        [MenuItem("Tools/Antananarivo/Create demo scene")]
        private static void CreateDemoScene()
        {
            SetupUrpAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject builder = new GameObject("Antananarivo procedural world");
            builder.AddComponent<AntananarivoSceneBuilder>();
            EditorSceneManager.SaveScene(scene, "Assets/Antananarivo/AntananarivoDemo.unity");
            Selection.activeGameObject = builder;
        }

        [MenuItem("Tools/Antananarivo/Setup URP renderer")]
        private static void SetupUrpRenderer()
        {
            SetupUrpAssets();
        }

        private static void SetupUrpAssets()
        {
            const string rendererPath = "Assets/Antananarivo/Settings/AntananarivoRenderer.asset";
            const string pipelinePath = "Assets/Antananarivo/Settings/AntananarivoURP.asset";
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset current)
            {
                Debug.Log($"URP is already active ({current.name}). Add the Antananarivo renderer features to its active renderer if needed.");
                return;
            }
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                Debug.LogWarning("A non-URP render pipeline is already assigned; it was left unchanged.");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Antananarivo/Settings"))
                AssetDatabase.CreateFolder("Assets/Antananarivo", "Settings");

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            if (rendererData == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create();
                if (pipeline == null)
                {
                    Debug.LogError("URP could not create a pipeline asset.");
                    return;
                }
                rendererData = pipeline.LoadBuiltinRendererData();
                if (rendererData == null)
                {
                    Debug.LogError("URP could not create its default forward renderer.");
                    return;
                }
                rendererData.name = "Antananarivo Forward Renderer";
                string moveError = AssetDatabase.MoveAsset("Assets/UniversalRenderer.asset", rendererPath);
                if (!string.IsNullOrEmpty(moveError))
                {
                    Debug.LogError($"Could not move the URP renderer asset: {moveError}");
                    return;
                }
                rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(rendererPath);
            }
            if (rendererData == null)
            {
                Debug.LogError("URP did not create its Universal Renderer data asset.");
                return;
            }
            if (pipeline == null)
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);

            if (!rendererData.rendererFeatures.Exists(feature => feature is ScreenSpaceAmbientOcclusion))
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "Antananarivo SSAO";
                ssao.SetActive(true);
                AssetDatabase.AddObjectToAsset(ssao, rendererData);
                rendererData.rendererFeatures.Add(ssao);
            }

            if (!rendererData.rendererFeatures.Exists(feature => feature is AntananarivoVolumetricShaftsFeature))
            {
                var shafts = ScriptableObject.CreateInstance<AntananarivoVolumetricShaftsFeature>();
                shafts.name = "Antananarivo sun shafts";
                shafts.SetActive(true);
                AssetDatabase.AddObjectToAsset(shafts, rendererData);
                rendererData.rendererFeatures.Add(shafts);
            }

            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath) == null)
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Antananarivo URP renderer is active with SSAO and depth-aware sun shafts.");
        }

        [MenuItem("Tools/Antananarivo/Create static OBJ preview")]
        private static void CreateStaticObjPreview()
        {
            const string modelPath = "Assets/Antananarivo/Models/AntananarivoProceduralMap.obj";
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                Debug.LogError($"Could not load {modelPath}. Run Tools/generate_obj_assets.py and let Unity import the model first.");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject map = Object.Instantiate(model);
            map.name = "Antananarivo static OBJ map";
            foreach (MeshFilter filter in map.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh != null && filter.GetComponent<MeshCollider>() == null)
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }

            GameObject cameraObject = new GameObject("Static map preview camera", typeof(Camera));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 170f, -300f);
            cameraObject.transform.LookAt(new Vector3(0f, 12f, 0f));
            cameraObject.GetComponent<Camera>().farClipPlane = 1600f;
            GameObject sunObject = new GameObject("Preview sun", typeof(Light));
            sunObject.transform.rotation = Quaternion.Euler(28f, -35f, 0f);
            sunObject.GetComponent<Light>().type = LightType.Directional;
            sunObject.GetComponent<Light>().shadows = LightShadows.Soft;

            EditorSceneManager.SaveScene(scene, "Assets/Antananarivo/AntananarivoStaticOBJ.unity");
            Selection.activeGameObject = map;
        }
    }
}
