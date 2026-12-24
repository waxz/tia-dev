using System;
using System.IO;
using System.Linq;
using Siemens.Engineering;

namespace OpennessCli
{
    /// <summary>
    /// One connection to TIA Portal and at most one project. Either starts its own TIA Portal
    /// (headless unless --ui) or attaches to a running one (--attach). Only what it opened itself
    /// is saved without being asked, and closed again on Dispose.
    /// </summary>
    internal sealed class Session : IDisposable
    {
        private readonly string projectPath;
        private readonly string attachTo;
        private readonly bool withUi;
        private readonly bool upgrade;
        private readonly bool? save;

        private TiaPortal portal;
        private Project project;
        private bool ownsProject;

        public Session(Args args)
        {
            projectPath = args.Get("project") ?? Environment.GetEnvironmentVariable("TIA_PROJECT");
            attachTo = args.Get("attach");
            withUi = args.Has("ui");
            upgrade = args.Has("upgrade");
            save = args.Has("no-save") ? false : args.Has("save") ? true : (bool?)null;
        }

        public TiaPortal Portal => portal ?? (portal = Connect());

        public Project Project => project ?? (project = OpenProject());

        private TiaPortal Connect()
        {
            if (attachTo == null)
            {
                Console.Error.WriteLine("Starting TIA Portal " + (withUi ? "with" : "without") + " user interface...");
                return new TiaPortal(withUi
                    ? TiaPortalMode.WithUserInterface
                    : TiaPortalMode.WithoutUserInterface);
            }

            var processes = TiaPortal.GetProcesses();
            if (attachTo != "auto")
            {
                if (!int.TryParse(attachTo, out var id)) throw new UsageException("--attach takes a process id or 'auto'");
                var match = processes.FirstOrDefault(p => p.Id == id)
                            ?? throw new InvalidOperationException($"No TIA Portal process with id {id}");
                return match.Attach();
            }

            if (processes.Count != 1)
                throw new InvalidOperationException(
                    $"--attach auto needs exactly one running TIA Portal, found {processes.Count} (see 'info')");
            return processes[0].Attach();
        }

        private Project OpenProject()
        {
            var tia = Portal;
            if (projectPath == null)
            {
                if (tia.Projects.Count == 0)
                    throw new UsageException("no project: pass --project <file.ap21>, set TIA_PROJECT, or --attach");
                return tia.Projects[0];
            }

            var file = new FileInfo(Path.GetFullPath(projectPath));
            var open = tia.Projects.FirstOrDefault(p =>
                string.Equals(p.Path.FullName, file.FullName, StringComparison.OrdinalIgnoreCase));
            if (open != null) return open;

            if (!file.Exists) throw new FileNotFoundException("Project not found: " + file.FullName);
            ownsProject = true;
            return upgrade ? tia.Projects.OpenWithUpgrade(file) : tia.Projects.Open(file);
        }

        /// <summary>Takes over a project this session just created or retrieved.</summary>
        public void Adopt(Project created)
        {
            Close();
            project = created;
            ownsProject = true;
        }

        /// <summary>Call after a command changed the project.</summary>
        public void Changed()
        {
            if (project == null) return;
            if (save ?? ownsProject)
            {
                project.Save();
                Console.Error.WriteLine("Project saved.");
            }
            else
            {
                Console.Error.WriteLine("Project changed but not saved (pass --save to save).");
            }
        }

        public void Close()
        {
            if (ownsProject) project?.Close();
            project = null;
            ownsProject = false;
        }

        public void Dispose()
        {
            try { Close(); }
            finally
            {
                // Disposing a TiaPortal this process started ends it; an attached one stays running.
                portal?.Dispose();
                portal = null;
            }
        }
    }
}
