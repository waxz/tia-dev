using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Win32;

namespace OpennessCli
{
    internal static class Program
    {
        private static string apiDirectory;

        /// <summary>Entry point, called by the launcher (launcher/Launcher.cs).</summary>
        private static int Run(string[] argv)
        {
            // Register before any method that mentions a Siemens type is compiled.
            LoadOpennessOnDemand();
            return Start(argv);
        }

        internal static void LoadOpennessOnDemand() => AppDomain.CurrentDomain.AssemblyResolve += Resolve;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Start(string[] argv) => Cli.Run(argv);

        private static Assembly Resolve(object sender, ResolveEventArgs e)
        {
            var name = new AssemblyName(e.Name).Name;
            if (!name.StartsWith("Siemens.", StringComparison.Ordinal)) return null;

            var directory = apiDirectory ?? (apiDirectory = FindApiDirectory());
            if (directory == null) return null;

            var path = Path.Combine(directory, name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        }

        /// <summary>Folder of the Openness assemblies of the version this exe was built against.</summary>
        internal static string FindApiDirectory()
        {
            var overridden = Environment.GetEnvironmentVariable("TIA_OPENNESS_API");
            if (!string.IsNullOrEmpty(overridden)) return overridden;

            var version = BuiltAgainst();
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = hklm.OpenSubKey(
                $@"SOFTWARE\Siemens\Automation\Openness\{version.Major}.0\PublicAPI\{version}\net48"))
            {
                var dll = key?.GetValue("Siemens.Engineering.Base") as string;
                return dll == null ? null : Path.GetDirectoryName(dll);
            }
        }

        internal static Version BuiltAgainst()
        {
            foreach (var reference in Assembly.GetExecutingAssembly().GetReferencedAssemblies())
                if (reference.Name == "Siemens.Engineering.Base") return reference.Version;
            return new Version(21, 0, 0, 0);
        }
    }
}
