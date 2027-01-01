using System.IO;
using CriticalMass.Runtime.Game;
using UnityEditor;
using UnityEngine;

namespace CriticalMass.Editor
{
    /// <summary>The Editor's switch for the match record (tools/data/README.md): on until the Editor closes, one file a match in
    /// Logs/match-records of the project, which Git leaves alone.</summary>
    public static class MatchRecordMenu
    {
        const string Item = "Critical Mass/Dev/Match record";
        static string Asked => SessionState.GetString(MatchRecorder.EditorKey, "");

        [MenuItem(Item)]
        static void Toggle()
        {
            bool on = Asked.Length == 0;
            string folder = on ? Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/match-records")) : "";
            if (on) Directory.CreateDirectory(folder);
            SessionState.SetString(MatchRecorder.EditorKey, folder);
            Debug.Log(MatchRecorder.LogTag + (on ? " on from the next Play: Logs/match-records" : " off from the next Play"));
        }

        [MenuItem(Item, true)]
        static bool Check()
        {
            Menu.SetChecked(Item, Asked.Length > 0);
            return true;
        }
    }
}
