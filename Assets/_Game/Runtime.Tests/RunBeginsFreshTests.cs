using System;
using System.Reflection;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>In the Editor statics outlive a run while the clock and the frames begin again at 0. A time left over from the last run lay in the
    /// future: every press on the title page was ignored until the new run had lasted as long as the old one.</summary>
    public class RunBeginsFreshTests
    {
        /// <summary>What Unity does with a type when a run begins.</summary>
        static void BeginRun(Type t)
        {
            int n = 0;
            foreach (MethodInfo m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var a = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                if (a == null || a.loadType != RuntimeInitializeLoadType.SubsystemRegistration) continue;
                m.Invoke(null, null);
                n++;
            }
            Assert.Greater(n, 0, t.Name + " resets nothing when a run begins");
        }

        static FieldInfo Field(Type t, string name)
        {
            FieldInfo f = t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) ??
                          t.GetField("<" + name + ">k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(f, t.Name + "." + name);
            return f;
        }

        [Test]
        public void ThePauseMenusBlockDoesNotOutliveTheRun()
        {
            MenuItem.SubmitBlockedUntil = float.MaxValue;
            BeginRun(typeof(MenuItem));
            Assert.AreEqual(0f, MenuItem.SubmitBlockedUntil);
            Assert.AreEqual(0, MenuItem.BlockedSince);
        }

        [TestCase(typeof(EarlyPress), "_giveUp")]
        [TestCase(typeof(CharacterPanel), "ClosedFrame")]
        [TestCase(typeof(CriticalMass.Runtime.Menus.Characters.CharactersScreen), "ClosedFrame")]
        [TestCase(typeof(CriticalMass.Runtime.Online.OnlineChatHud), "_closedFrame")]
        [TestCase(typeof(CriticalMass.Runtime.Online.OnlineMenuScreen), "s_namingEnded")]
        [TestCase(typeof(ToastLane), "_until")]
        [TestCase(typeof(HudZones), "_promptRowFrame")]
        [TestCase(typeof(HudZones), "_fullPanelFrame")]
        [TestCase(typeof(CriticalMass.Runtime.Audio.MusicDirector), "_duckUntil")]
        public void NoTimeOfTheLastRunLiesAhead(Type t, string name)
        {
            FieldInfo f = Field(t, name);
            f.SetValue(null, f.FieldType == typeof(int) ? (object)1000000 : 1000000f);
            BeginRun(t);
            Assert.LessOrEqual(Convert.ToDouble(f.GetValue(null)), 0.0, t.Name + "." + name);
        }
    }
}
