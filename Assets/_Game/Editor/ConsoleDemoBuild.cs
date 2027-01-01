using System.IO;
using System.Linq;
using UnityEditor;

namespace CriticalMass.Editor
{
    /// <summary>The demo as a console package: the steps of <see cref="Build"/> (-demoBuild) with the settings of <see cref="ConsoleBuild"/>.</summary>
    public static class ConsoleDemoBuild
    {
        const string LinkXml = "Assets/link.xml";

        public static void Run() => ConsoleBuild.Guard(() =>
        {
            Build.WriteStamp(BuildTarget.WSAPlayer, false);   // first: the settings below are changes git would call "dirty"
            ConsoleBuild.Configure("Critical Mass", "CriticalMassDemo", "Assets/_Game/Settings/CriticalMass_URP_Low.asset");
            // The game finds its screens and some fields by name (OverlayRegistry, ClassSwitch, MomentServices), which the
            // code stripper cannot see. Written for this build only: a link.xml in the project would change the PC players too.
            File.WriteAllText(LinkXml, "<linker>\n" + string.Concat(new[] { "CriticalMass.Sim", "CriticalMass.Net", "CriticalMass.Runtime" }
                .Select(a => $"  <assembly fullname=\"{a}\" preserve=\"all\"/>\n")) + "</linker>\n");
            AssetDatabase.ImportAsset(LinkXml, ImportAssetOptions.ForceSynchronousImport);
            Art.ArtCatalogBuilder.Build();
            try
            {
                ConsoleBuild.Export(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    ConsoleBuild.Arg("-buildOutput", "Builds/Console"), new[] { "CM_DEMO_BUILD" });
            }
            finally
            {
                Build.DeleteStamp();
                AssetDatabase.DeleteAsset(LinkXml);
            }
        });
    }
}
