using System;
using System.IO;
using System.Reflection;

/// <summary>Runs tia.core.dll from its own folder. Changing this file means approving tia.exe again.</summary>
internal static class Launcher
{
    [STAThread]
    private static int Main(string[] argv)
    {
        var folder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        var core = Assembly.LoadFrom(Path.Combine(folder, "tia.core.dll"));
        var run = core.GetType("OpennessCli.Program", true)
            .GetMethod("Run", BindingFlags.Static | BindingFlags.NonPublic);
        return (int)run.Invoke(null, new object[] { argv });
    }
}
