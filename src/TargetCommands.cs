using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using Siemens.Engineering.Connection;
using Siemens.Engineering.Download;
using Siemens.Engineering.Download.Configurations;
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
            foreach (var mode in Provider(session, args).Configuration.Modes)
            {
                Console.WriteLine($"mode \"{mode.Name}\"");
                foreach (var pc in mode.PcInterfaces)
                {
                    Console.WriteLine($"  interface \"{pc.Name}\" number {pc.Number}");
                    foreach (var target in pc.TargetInterfaces)
                        Console.WriteLine($"    target \"{target.Name}\"");
                }
            }
            return 0;
        }

        public static int Download(Session session, Args args)
        {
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

            var password = Password();
            var unanswered = new List<string>();
            configuration.OnlineLegitimation += online => Legitimate(online, password, args.Has("trust-plc"));

            var result = provider.Download(target,
                pre => Answer(pre, password, args.Has("allow-stop"), !args.Has("no-start"), unanswered),
                post => Answer(post, password, args.Has("allow-stop"), !args.Has("no-start"), unanswered),
                options);

            Print(result.Messages, 0);
            Console.WriteLine($"{result.State}: {result.ErrorCount} error(s), {result.WarningCount} warning(s)");
            foreach (var message in unanswered.Distinct())
                Console.Error.WriteLine("left unanswered: " + message);
            return result.ErrorCount == 0 ? 0 : 1;
        }

        private static SecureString Password()
        {
            var text = Environment.GetEnvironmentVariable("TIA_PLC_PASSWORD");
            if (string.IsNullOrEmpty(text)) return null;
            var secure = new SecureString();
            foreach (var c in text) secure.AppendChar(c);
            secure.MakeReadOnly();
            return secure;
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

        // Only the questions of an ordinary download are answered. Anything that would delete data,
        // overwrite a memory card or reset the module keeps TIA's default, which aborts if it must.
        private static void Answer(DownloadConfiguration question, SecureString password, bool allowStop, bool start,
            List<string> unanswered)
        {
            switch (question)
            {
                case StopModules stop when allowStop:
                    stop.CurrentSelection = StopModulesSelections.StopAll;
                    break;
                case StopModules stop:
                    unanswered.Add($"{stop.Message} (pass --allow-stop to stop the CPU)");
                    break;
                case StartModules run:
                    if (start) run.CurrentSelection = StartModulesSelections.StartModule;
                    break;
                case AlarmTextLibrariesDownload texts:
                    texts.CurrentSelection = AlarmTextLibrariesDownloadSelections.ConsistentDownload;
                    break;
                case DownloadCheckConfiguration check:
                    check.Checked = true;
                    break;
                case DownloadPasswordConfiguration secret when password != null:
                    secret.SetPassword(password);
                    break;
                default:
                    unanswered.Add(question.Message);
                    break;
            }
        }

        private static void Print(DownloadResultMessageComposition messages, int depth)
        {
            foreach (var message in messages)
            {
                if (!string.IsNullOrEmpty(message.Message))
                    Console.WriteLine($"{new string(' ', depth * 2)}{message.State}: {message.Message}");
                Print(message.Messages, depth + 1);
            }
        }
    }
}
