# The debugger's way to put a package to sleep, wake it or end it, in a process of its own: on 2027-01-01 the order to sleep
# (or one of the two calls before it) never came back. Orders: hold, sleep, wake, release, each followed by the package's full name; quit.
$ErrorActionPreference = 'Stop'
function Say($t) { [Console]::Out.WriteLine($t); [Console]::Out.Flush() }
try {
  Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
[ComImport, Guid("F27C3930-8029-4AD1-94E3-3DBA417810C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IPackageDebugSettings {
  void EnableDebugging([MarshalAs(UnmanagedType.LPWStr)] string package, [MarshalAs(UnmanagedType.LPWStr)] string debugger, IntPtr environment);
  void DisableDebugging([MarshalAs(UnmanagedType.LPWStr)] string package);
  void Suspend([MarshalAs(UnmanagedType.LPWStr)] string package);
  void Resume([MarshalAs(UnmanagedType.LPWStr)] string package);
}
[ComImport, Guid("B1AEC16F-2383-4852-B0E9-8F0B1DC66B4D")] public class PackageDebugSettings { }
public static class Life {
  static readonly IPackageDebugSettings S = (IPackageDebugSettings)new PackageDebugSettings();
  public static void Hold(string p) { S.EnableDebugging(p, null, IntPtr.Zero); }
  public static void Release(string p) { S.DisableDebugging(p); }
  public static void Sleep(string p) { S.Suspend(p); }
  public static void Wake(string p) { S.Resume(p); }
}
'@
  Say 'ready'
} catch { Say "no: $($_.Exception.Message)" }
while ($null -ne ($line = [Console]::In.ReadLine())) {
  try {
    $w = $line.Trim() -split ' ', 2
    switch ($w[0]) {
      'hold' { [Life]::Hold($w[1]) }
      'sleep' { [Life]::Sleep($w[1]) }
      'wake' { [Life]::Wake($w[1]) }
      'release' { [Life]::Release($w[1]) }
      'quit' { Say 'bye'; exit 0 }
    }
    Say 'done'
  } catch { Say "no: $($_.Exception.Message)" }
}
