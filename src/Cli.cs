using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using Siemens.Engineering;

namespace OpennessCli
{
    internal static class Cli
    {
        private const string Help = @"tia - command line for TIA Portal Openness

  tia <command> [options]

Session
  info                                   installed API, user group, running TIA Portals
  shell                                  read commands from stdin; TIA and the project stay open
  serve                                  the same for programs: JSON in, JSON out (see python/)

Project
  project info                           name, path, PLCs
  project new <directory> <name>         create an empty project
  project archive <directory> <name>     write a compressed archive (.zap21)
  project retrieve <archive> <directory> unpack an archive into a project
  devices                                stations and their modules
  catalog <text>                         search the hardware catalog for type identifiers
  device add <typeIdentifier> <name> [station]
  device plug <typeIdentifier> <name> <slot> [--device <plc>]   add a module to the PLC's rack
  device ip <address> [--mask <mask>] [--device <plc>]          address of the PLC's first interface

PLC software (--device <plc> when the project has more than one; --unit <name> for a software unit)
  units list
  blocks|types|tags list
  blocks|types|tags export <directory> [--name <wildcard>]     one file per object
      [--format xml|sd]                   SimaticML XML (default) or SimaticSD text (blocks, types)
  blocks|types|tags import <file or directory>... [--folder <group>]
  source import <file.scl|.stl|.db|.udt>... [--keep]           generate blocks from text sources
  source export <file.scl> <name>... [--with-deps]             text source of blocks or types
  compile [--hardware]

Target (changes a PLC)
  interfaces                             download modes, PC interfaces and target interfaces
  download --mode <m> --interface <i> [--number <n>] [--target <t>] --yes
           [--allow-stop] [--no-start] [--hardware] [--changes] [--trust-plc]
           [--answer <question>=<choice>]...   reply to a question TIA asks during the download
  download --list-answers                every question and its choices; connects to nothing
           the PLC password is read from the TIA_PLC_PASSWORD environment variable

Options
  -p, --project <file.ap21>   project to open (or TIA_PROJECT)
  --attach <pid|auto>         use a running TIA Portal instead of starting one
  --ui                        start TIA Portal with its window
  --upgrade                   upgrade an older project on open
  --save | --no-save          default: save only projects this command opened itself

Exit code: 0 done, 1 failed, 2 wrong usage.";

        public static int Run(string[] argv)
        {
            try
            {
                var args = new Args(argv);
                var command = args[0];
                if (command == null || command == "help" || args.Has("help"))
                {
                    Console.WriteLine(Help);
                    return command == null && !args.Has("help") ? 2 : 0;
                }

                using (var session = new Session(args))
                {
                    if (command == "shell") return Shell(session);
                    if (command != "serve") return Execute(session, args);
                    Serve.RunOnStandardStreams(request => InSession(session, request), Report);
                    return 0;
                }
            }
            catch (Exception e)
            {
                return Report(e);
            }
        }

        private static int Shell(Session session)
        {
            var worst = 0;
            while (true)
            {
                if (!Console.IsInputRedirected) Console.Write("tia> ");
                var line = Console.ReadLine();
                if (line == null) break;
                line = line.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                if (line == "exit" || line == "quit") break;

                int code;
                try
                {
                    code = InSession(session, new Args(Args.Tokenize(line)));
                }
                catch (Exception e)
                {
                    code = Report(e);
                }

                worst = Math.Max(worst, code);
                // A script stops at its first failure; a person at the prompt carries on.
                if (code != 0 && Console.IsInputRedirected) break;
            }
            return worst;
        }

        /// <summary>One command of 'shell' or 'serve', which share the session of the command line.</summary>
        private static int InSession(Session session, Args args)
        {
            var global = args.OptionNames.FirstOrDefault(o =>
                o == "project" || o == "attach" || o == "ui" || o == "upgrade" || o == "save" || o == "no-save");
            if (global != null) throw new UsageException($"--{global} belongs on the 'tia shell' or 'serve' command line");
            if (args[0] != "help") return Execute(session, args);
            Console.WriteLine(Help);
            return 0;
        }

        private static int Execute(Session session, Args args)
        {
            switch (args[0])
            {
                case "info": return Info();
                case "project": return ProjectCommands.Project(session, args);
                case "devices": return ProjectCommands.Devices(session);
                case "catalog": return ProjectCommands.Catalog(session, args);
                case "device": return ProjectCommands.Device(session, args);
                case "blocks":
                case "types":
                case "tags": return SoftwareCommands.Objects(session, args);
                case "units": return SoftwareCommands.Units(session, args);
                case "source": return SoftwareCommands.Source(session, args);
                case "compile": return SoftwareCommands.Compile(session, args);
                case "interfaces": return TargetCommands.Interfaces(session, args);
                case "download": return TargetCommands.Download(session, args);
                default: throw new UsageException($"unknown command '{args[0]}' (see 'tia help')");
            }
        }

        private static int Info()
        {
            Console.WriteLine($"Built against Openness {Program.BuiltAgainst()}");
            Console.WriteLine($"Assemblies  {Program.FindApiDirectory() ?? "NOT FOUND"}");

            using (var identity = WindowsIdentity.GetCurrent())
            {
                var member = new WindowsPrincipal(identity).IsInRole(Environment.MachineName + @"\Siemens TIA Openness");
                Console.WriteLine($"User group  {(member ? "in" : "NOT in")} 'Siemens TIA Openness'");
            }

            IList<TiaPortalProcess> processes = TiaPortal.GetProcesses();
            Reply.Data = new
            {
                openness = Program.BuiltAgainst().ToString(),
                processes = processes.Select(p => new
                    { id = p.Id, mode = p.Mode.ToString(), project = p.ProjectPath?.FullName }).ToList()
            };
            Console.WriteLine($"Running     {processes.Count} TIA Portal process(es)");
            foreach (var p in processes)
                Console.WriteLine($"  {p.Id,6}  {p.Mode,-20} {p.ProjectPath?.FullName ?? "(no project)"}");
            return 0;
        }

        private static int Report(Exception e)
        {
            if (e is UsageException)
            {
                Console.Error.WriteLine("usage: " + e.Message);
                return 2;
            }

            Console.Error.WriteLine("error: " + e.Message.Trim());
            for (var inner = e.InnerException; inner != null; inner = inner.InnerException)
                Console.Error.WriteLine("  " + inner.Message.Trim());
            if (e.GetType().Name == "EngineeringSecurityException")
                Console.Error.WriteLine(
                    "Allow this program in the TIA Portal Openness dialog, and check the 'Siemens TIA Openness' user group.");
            return 1;
        }
    }
}
