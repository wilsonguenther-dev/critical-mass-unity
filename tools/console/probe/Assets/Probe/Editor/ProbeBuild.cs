using CriticalMass.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>The tiny proof package: one lit cube with the game's toon shader and outline, one line of text, moved by a controller.</summary>
public static class ProbeBuild
{
    const string Scene = "Assets/Probe/Probe.unity", ToonPath = "Assets/Probe/ProbeToon.mat";

    public static void Run() => ConsoleBuild.Guard(() =>
    {
        ConsoleBuild.Configure("CM Probe", "CriticalMassProbe", "Assets/_Game/Settings/CriticalMass_URP_Low.asset");
        PlayerSettings.SplashScreen.show = false;
        Shader toon = Shader.Find("CM/Toon");
        if (toon == null) throw new System.Exception("CM/Toon is not in the project");
        var mat = new Material(toon);
        mat.SetFloat("_OutlineSource", 1f);
        mat.SetFloat("_OutlinePx", 6f);
        AssetDatabase.CreateAsset(mat, ToonPath);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Probe");
        go.AddComponent<Probe>().Toon = mat;
        EditorSceneManager.SaveScene(scene, Scene);
        ConsoleBuild.Export(new[] { Scene }, ConsoleBuild.Arg("-buildOutput", "Export"), null);
    });
}
