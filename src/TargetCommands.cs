using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using Siemens.Engineering.Connection;
using Siemens.Engineering.Download;
using Siemens.Engineering.Online.Configurations;

namespace OpennessCli
{
    /// <summary>Commands that reach a PLC or PLCSIM.</summary>
    internal static class TargetCommands
    {
        private static DownloadProvider Provider(Session session, Args args)
        {
            var plc = Plc.Find(session.Project, args.Get("device"));
            return plc.Cpu.GetService<DownloadProvider>()
                   ?? throw new InvalidOperationException($"{plc.Name} offers no download (R/H systems are not supported)");
        }

        public static int Interfaces(Session session, Args args)
        {
            var found = new List<object>();
            Reply.Data = found;
            foreach (var mode in Provider(session, args).Configuration.Modes)
            {
                Console.WriteLine($"mode \"{mode.Name}\"");
                foreach (var pc in mode.PcInterfaces)
                {
                    Console.WriteLine($"  interface \"{pc.Name}\" number {pc.Number}");
                    found.Add(new
                    {
                        mode = mode.Name, name = pc.Name, number = pc.Number,
                        targets = pc.TargetInterfaces.Select(i => i.Name).ToList()
                    });
                    foreach (var target in pc.TargetInterfaces)
                        Console.WriteLine($"    target \"{target.Name}\"");
                }
            }
            return 0;
        }

        public static int Download(Session session, Args args)
        {
            if (args.Has("list-answers"))
            {
                Answers.List();
                return 0;
            }

            var answers = new Answers(args);
            var modeName = args.NeedOption("mode");
            var interfaceName = args.NeedOption("interface");
            if (!int.TryParse(args.Get("number", "1"), out var number)) throw new UsageException("--number takes a number");
            if (!args.Has("yes"))
                throw new UsageException("download changes a PLC: check the target, then add --yes");

            var provider = Provider(session, args);
            var configuration = provider.Configuration;
            var mode = configuration.Modes.Find(modeName)
                       ?? throw new InvalidOperationException($"No mode '{modeName}' (see 'interfaces')");
            var pc = mode.PcInterfaces.Find(interfaceName, number)
                     ?? throw new InvalidOperationException($"No interface '{interfaceName}' number {number} (see 'interfaces')");
            var targetName = args.Get("target");
            var targets = pc.TargetInterfaces.ToList();
            var target = targetName == null
                ? (targets.Count == 1 ? targets[0] : throw new UsageException(
                    "choose --target: " + string.Join(", ", targets.Select(t => $"\"{t.Name}\""))))
                : targets.FirstOrDefault(t => t.Name == targetName)
                  ?? throw new InvalidOperationException($"No target interface '{targetName}'");

            var options = args.Has("changes") ? DownloadOptions.SoftwareOnlyChanges : DownloadOptions.Software;
            if (args.Has("hardware")) options |= DownloadOptions.Hardware;

            configuration.OnlineLegitimation +=
                online => Legitimate(online, Answers.Password(null), args.Has("trust-plc"));

            var result = provider.Download(target, answers.Answer, answers.Answer, options);

            var messages = new List<object>();
            Print(result.Messages, 0, messages);
            Reply.Data = new
            {
                state = result.State.ToString(),
                errors = result.ErrorCount,
                warnings = result.WarningCount,
                messages
            };
            Console.WriteLine($"{result.State}: {result.ErrorCount} error(s), {result.WarningCount} warning(s)");
            answers.Report();
            return result.ErrorCount == 0 ? 0 : 1;
        }

        private static void Legitimate(OnlineConfiguration online, SecureString password, bool trust)
        {
            switch (online)
            {
                case TlsVerificationConfiguration tls:
                    Console.Error.WriteLine($"PLC certificate of {tls.PlcName}: {tls.VerificationInfo}");
                    if (trust) tls.CurrentSelection = TlsVerificationConfigurationSelection.Trusted;
                    else Console.Error.WriteLine("Not trusted; pass --trust-plc after checking the certificate.");
                    break;
                case OnlinePasswordConfiguration protectedAccess when password != null:
                    protectedAccess.SetPassword(password);
                    break;
            }
        }

        private static void Print(DownloadResultMessageComposition messages, int depth, List<object> all)
        {
            foreach (var message in messages)
            {
                if (!string.IsNullOrEmpty(message.Message))
                {
                    Console.WriteLine($"{new string(' ', depth * 2)}{message.State}: {message.Message}");
                    all.Add(new { state = message.State.ToString(), text = message.Message, depth });
                }
                Print(message.Messages, depth + 1, all);
            }
        }
    }
}
