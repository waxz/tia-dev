using System;
using System.IO;
using System.Linq;
using Siemens.Engineering;

namespace OpennessCli
{
    internal static class ProjectCommands
    {
        public static int Project(Session session, Args args)
        {
            switch (args.Need(1, "project action"))
            {
                case "info":
                {
                    var project = session.Project;
                    Console.WriteLine($"Name     {project.Name}");
                    Console.WriteLine($"Path     {project.Path.FullName}");
                    Console.WriteLine($"Modified {project.LastModified:u}{(project.IsModified ? " (unsaved changes)" : "")}");
                    foreach (var plc in Plc.All(project))
                        Console.WriteLine($"PLC      {plc.Name}  (station {plc.Device.Name}, {plc.Cpu.TypeIdentifier})");
                    return 0;
                }
                case "new":
                {
                    var directory = new DirectoryInfo(Path.GetFullPath(args.Need(2, "directory")));
                    var name = args.Need(3, "project name");
                    session.Adopt(session.Portal.Projects.Create(directory, name));
                    Console.WriteLine(session.Project.Path.FullName);
                    return 0;
                }
                case "archive":
                {
                    var directory = new DirectoryInfo(Path.GetFullPath(args.Need(2, "directory")));
                    var name = args.Need(3, "archive name");
                    if (!name.Contains(".")) name += ".zap" + Program.BuiltAgainst().Major;
                    var project = session.Project;
                    if (project.IsModified)
                        throw new InvalidOperationException("The project has unsaved changes; save it first");
                    directory.Create();
                    project.Archive(directory, name, ProjectArchivationMode.Compressed);
                    Console.WriteLine(Path.Combine(directory.FullName, name));
                    return 0;
                }
                case "retrieve":
                {
                    var archive = new FileInfo(Path.GetFullPath(args.Need(2, "archive")));
                    var directory = new DirectoryInfo(Path.GetFullPath(args.Need(3, "directory")));
                    session.Adopt(args.Has("upgrade")
                        ? session.Portal.Projects.RetrieveWithUpgrade(archive, directory)
                        : session.Portal.Projects.Retrieve(archive, directory));
                    Console.WriteLine(session.Project.Path.FullName);
                    return 0;
                }
                default:
                    throw new UsageException("project info|new|archive|retrieve");
            }
        }

        public static int Devices(Session session)
        {
            foreach (var device in Plc.Devices(session.Project))
            {
                Console.WriteLine($"{device.Name}  [{device.TypeIdentifier}]");
                foreach (var item in Plc.Items(device.DeviceItems).Where(i => !string.IsNullOrEmpty(i.TypeIdentifier)))
                    Console.WriteLine($"  {item.Name,-30} {item.TypeIdentifier}");
            }
            return 0;
        }

        public static int Catalog(Session session, Args args)
        {
            var entries = session.Portal.HardwareCatalog.Find(args.Need(1, "search text"));
            var count = 0;
            foreach (var entry in entries)
            {
                Console.WriteLine($"{entry.TypeIdentifier,-50} {entry.TypeName}");
                count++;
            }
            Console.Error.WriteLine($"{count} entries");
            return 0;
        }

        public static int Device(Session session, Args args)
        {
            if (args.Need(1, "device action") != "add") throw new UsageException("device add <typeIdentifier> <name> [station]");
            var type = args.Need(2, "type identifier, e.g. OrderNumber:6ES7 516-3AP03-0AB0/V3.1");
            var name = args.Need(3, "name");
            var station = args[4] ?? name + "_station";

            session.Project.Devices.CreateWithItem(type, name, station);
            Console.WriteLine($"Added {name} (station {station})");
            session.Changed();
            return 0;
        }
    }
}
