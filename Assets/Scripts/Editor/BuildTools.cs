using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// One-click setup and WebGL build. Runs setup automatically the first time the project opens.
/// Also the entry point for CI: -executeMethod BuildTools.BuildWebGL (GameCI: buildMethod: BuildTools.BuildWebGL).
[InitializeOnLoad]
public static class BuildTools
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    static BuildTools()
    {
        EditorApplication.delayCall += () => { if (!File.Exists(ScenePath)) Setup(); };
    }

    [MenuItem("Rush Hour Rider/1. Set up project")]
    public static void Setup()
    {
        // 1. An empty scene; Game boots itself at runtime and builds Midtown in code.
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        // 2. Shaders that are only found by name at runtime must be included in the build.
        var so = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "RHR/Flat", "RHR/SkyGradient", "Unlit/Color", "Unlit/Texture", "RHR/Text3D", "RHR/UnlitAlpha" })
        {
            var sh = Shader.Find(name); if (!sh) { Debug.LogWarning("Shader not found: " + name); continue; }
            bool has = false;
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) has = true;
            if (has) continue;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        }
        // Fog is turned on in code, so keep the linear fog variant (automatic stripping would drop it).
        var fs = so.FindProperty("m_FogStripping"); if (fs != null) fs.intValue = 1;
        var fl = so.FindProperty("m_FogKeepLinear"); if (fl != null) fl.boolValue = true;
        so.ApplyModifiedProperties();

        // 3. Player and WebGL settings.
        PlayerSettings.companyName = "Rush Hour Rider";
        PlayerSettings.productName = "Rush Hour Rider";
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.runInBackground = true;
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // works on static hosts that do not send gzip headers
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
        QualitySettings.shadows = ShadowQuality.Disable; // flat art style: no cast shadows
        AssetDatabase.SaveAssets();
        Debug.Log("Rush Hour Rider: project set up. Press Play, or use Rush Hour Rider > 2. Build WebGL.");
    }

    [MenuItem("Rush Hour Rider/2. Build WebGL")]
    public static void BuildFromMenu() => Build("Build/WebGL");

    /// CI entry point. Honors GameCI's -customBuildPath, otherwise builds to Build/WebGL.
    public static void BuildWebGL()
    {
        string path = "Build/WebGL";
        var a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-customBuildPath") path = a[i + 1];
        Build(path);
    }

    static void Build(string path)
    {
        Setup();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        var s = report.summary;
        Debug.Log("Build " + s.result + ": " + s.outputPath + " (" + (s.totalSize / 1048576f).ToString("0.0") + " MB, " + s.totalErrors + " errors)");
        if (Application.isBatchMode) EditorApplication.Exit(s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
