using System.Collections.Generic;
using System.IO;
using TrainIdle.Core;
using TrainIdle.Data;
using TrainIdle.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainIdle.EditorTools
{
    /// <summary>Editor menu utilities for project setup and content pipeline hygiene.</summary>
    public static class ProjectTools
    {
        private const string DatabasePath = "Assets/_Project/Data/DefinitionDatabase.asset";
        private const string BootstrapScenePath = "Assets/_Project/Scenes/Bootstrap.unity";

        [MenuItem("TrainIdle/Definitions/Rebuild Database")]
        public static DefinitionDatabase RebuildDatabase()
        {
            DefinitionDatabase db = AssetDatabase.LoadAssetAtPath<DefinitionDatabase>(DatabasePath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<DefinitionDatabase>();
                AssetDatabase.CreateAsset(db, DatabasePath);
            }

            List<GameDefinition> all = new List<GameDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:GameDefinition"))
            {
                GameDefinition def = AssetDatabase.LoadAssetAtPath<GameDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def != null) all.Add(def);
            }

            all.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            db.SetDefinitions(all);
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();

            List<string> errors = db.Validate();
            foreach (string error in errors) Debug.LogError($"[DefinitionDatabase] {error}", db);
            Debug.Log($"[DefinitionDatabase] {all.Count} definitions, {errors.Count} problem(s).", db);
            return db;
        }

        [MenuItem("TrainIdle/Setup/Create Bootstrap Scene")]
        public static void CreateBootstrapScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            DefinitionDatabase db = RebuildDatabase();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);

            GameObject bootstrapGo = new GameObject("GameBootstrap");
            GameBootstrap bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
            bootstrapGo.AddComponent<DebugOverlay>();

            SerializedObject so = new SerializedObject(bootstrap);
            so.FindProperty("definitions").objectReferenceValue = db;
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(BootstrapScenePath));
            EditorSceneManager.SaveScene(scene, BootstrapScenePath);
            AddToBuildSettingsFirst(BootstrapScenePath);
            Debug.Log($"Created {BootstrapScenePath} and set it as build scene 0.");
        }

        [MenuItem("TrainIdle/Save/Delete Save File")]
        public static void DeleteSaveFile()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play mode first (the running game would re-create the save on exit).");
                return;
            }

            new SaveSystem(SaveSystem.DefaultPath).Delete();
            Debug.Log($"Deleted save at {SaveSystem.DefaultPath}");
        }

        [MenuItem("TrainIdle/Save/Open Save Folder")]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        private static void AddToBuildSettingsFirst(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == scenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
