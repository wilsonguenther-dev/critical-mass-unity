using System;
using System.Globalization;
using System.IO;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(CriticalMass.Runtime.PlayTests.TestNames))]

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// Every test's name as it starts, in the log, and on GitHub also in artifacts/(mode)/tests-started.txt. The runner writes its results
    /// at the very end, so a run that stands still leaves nothing else: the last line names the test it stood in
    /// (tools/ci/needs_results.py reads it). Written before the test's own log checks begin, so they never see it.
    /// </summary>
    public sealed class TestNames : ITestRunCallback
    {
        public void RunStarted(ITest testsToRun) { }
        public void RunFinished(ITestResult testResults) { }
        public void TestFinished(ITestResult result) { }

        public void TestStarted(ITest test)
        {
            if (test.IsSuite) return;
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[CM.Test] " + test.FullName);
            if (Application.platform != RuntimePlatform.LinuxEditor || !Application.isBatchMode) return;
            try
            {
                string dir = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", Application.isPlaying ? "PlayMode" : "EditMode");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "tests-started.txt"),
                    DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + test.FullName + "\n");
            }
            catch (IOException e) { Debug.Log("[CM.Test] no tests-started.txt: " + e.Message); }
            catch (UnauthorizedAccessException e) { Debug.Log("[CM.Test] no tests-started.txt: " + e.Message); }
        }
    }
}
