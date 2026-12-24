using System;
using System.IO;
using System.Linq;
using Siemens.Engineering;
using Siemens.Engineering.HW.Features;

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
                    Reply.Data = new
                    {
                        name = project.Name,
                        path = project.Path.FullName,
                        modified = project.IsModified,
                        plcs = Plc.All(project).Select(p => new
                            { name = p.Name, station = p.Device.Name, type_identifier = p.Cpu.TypeIdentifier }).ToList()
                    };
                    return 0;
                }
                case "new":
                {
                    var directory = new DirectoryInfo(Path.GetFullPath(args.Need(2, "directory")));
                    var name = args.Need(3, "project name");
                    session.Adopt(session.Portal.Projects.Create(directory, name));
                    Console.WriteLine(session.Project.Path.FullName);
                    Reply.Data = session.Project.Path.FullName;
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
                    Reply.Data = Path.Combine(directory.FullName, name);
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
                    Reply.Data = session.Project.Path.FullName;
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
            Reply.Data = Plc.Devices(session.Project).Select(d => new
            {
                name = d.Name,
                type_identifier = d.TypeIdentifier,
                items = Plc.Items(d.DeviceItems).Where(i => !string.IsNullOrEmpty(i.TypeIdentifier))
                    .Select(i => new { name = i.Name, type_identifier = i.TypeIdentifier }).ToList()
            }).ToList();
            return 0;
        }

        public static int Catalog(Session session, Args args)
        {
            var entries = session.Portal.HardwareCatalog.Find(args.Need(1, "search text"));
            var found = entries.Select(e => new { type_identifier = e.TypeIdentifier, name = e.TypeName }).ToList();
            foreach (var entry in found) Console.WriteLine($"{entry.type_identifier,-50} {entry.name}");
            Console.Error.WriteLine($"{found.Count} entries");
            Reply.Data = found;
            return 0;
        }

        public static int Device(Session session, Args args)
        {
            switch (args.Need(1, "device action"))
            {
                case "add":
                {
                    var type = args.Need(2, "type identifier, e.g. OrderNumber:6ES7 516-3AP03-0AB0/V3.1");
                    var name = args.Need(3, "name");
                    var station = args[4] ?? name + "_station";
                    session.Project.Devices.CreateWithItem(type, name, station);
                    Console.WriteLine($"Added {name} (station {station})");
                    session.Changed();
                    return 0;
                }
                case "plug":
                {
                    var type = args.Need(2, "type identifier of the module");
                    var name = args.Need(3, "module name");
                    if (!int.TryParse(args.Need(4, "slot number"), out var slot))
                        throw new UsageException("the slot is a number");
                    var plc = Plc.Find(session.Project, args.Get("device"));
                    var rail = plc.Device.DeviceItems.FirstOrDefault(i => i.CanPlugNew(type, name, slot))
                               ?? throw new InvalidOperationException(
                                   $"{type} cannot be plugged into slot {slot} of {plc.Device.Name}");
                    rail.PlugNew(type, name, slot);
                    Console.WriteLine($"Plugged {name} into slot {slot}");
                    session.Changed();
                    return 0;
                }
                case "ip":
                {
                    var address = args.Need(2, "IP address");
                    var plc = Plc.Find(session.Project, args.Get("device"));
                    // The first interface of the station with a node is the CPU's X1.
                    var node = Plc.Items(plc.Device.DeviceItems)
                                   .Select(i => i.GetService<NetworkInterface>())
                                   .Where(n => n != null)
                                   .SelectMany(n => n.Nodes)
                                   .FirstOrDefault()
                               ?? throw new InvalidOperationException($"{plc.Name} has no network interface");
                    node.SetAttribute("Address", address);
                    if (args.Get("mask") != null) node.SetAttribute("SubnetMask", args.Get("mask"));
                    Console.WriteLine($"{plc.Name} {node.Name}: {node.GetAttribute("Address")}");
                    session.Changed();
                    return 0;
                }
                default:
                    throw new UsageException("device add|plug|ip");
            }
        }
    }
}
