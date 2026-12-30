using Antananarivo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AntananarivoEditor
{
    public static class AntananarivoSceneMenu
    {
        [MenuItem("Tools/Antananarivo/Create demo scene")]
        private static void CreateDemoScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject builder = new GameObject("Antananarivo procedural world");
            builder.AddComponent<AntananarivoSceneBuilder>();
            EditorSceneManager.SaveScene(scene, "Assets/Antananarivo/AntananarivoDemo.unity");
            Selection.activeGameObject = builder;
        }
    }
}
