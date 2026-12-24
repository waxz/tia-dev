using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security;
using Siemens.Engineering.Download.Configurations;

namespace OpennessCli
{
    /// <summary>
    /// Replies to the questions TIA asks during a download. Each question is a class of the
    /// installed API; --answer names that class, so no question needs code of its own.
    /// </summary>
    internal sealed class Answers
    {
        private readonly Dictionary<string, string> given = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> open = new List<string>();
        private readonly bool allowStop;

        /// <summary>Validates every --answer against the API, before anything is connected.</summary>
        public Answers(Args args)
        {
            allowStop = args.Has("allow-stop");

            // What an ordinary download needs. --answer overrides each of these.
            var defaults = new Dictionary<string, string>
            {
                { nameof(CheckBeforeDownload), "true" },
                { nameof(AlarmTextLibrariesDownload), "ConsistentDownload" },
                { nameof(ConsistentBlocksDownload), "ConsistentDownload" }
            };
            if (allowStop) defaults[nameof(StopModules)] = "StopAll";
            if (!args.Has("no-start")) defaults[nameof(StartModules)] = "StartModule";

            var questions = Questions().ToDictionary(t => t.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var pair in args.All("answer"))
            {
                var parts = pair.Split(new[] { '=' }, 2);
                if (parts.Length != 2) throw new UsageException($"--answer takes Question=Choice, not '{pair}'");
                if (!questions.TryGetValue(parts[0], out var type))
                    throw new UsageException($"no download question '{parts[0]}' (see 'download --list-answers')");
                var choices = Choices(type);
                if (!choices.Contains(parts[1], StringComparer.OrdinalIgnoreCase))
                    throw new UsageException(choices.Length == 0
                        ? $"{type.Name} takes no choice"
                        : $"{type.Name} takes {string.Join(", ", choices)}");
                given[type.Name] = parts[1];
            }

            foreach (var pair in defaults)
                if (!given.ContainsKey(pair.Key))
                {
                    given[pair.Key] = pair.Value;
                    used.Add(pair.Key);
                }
        }

        private static IEnumerable<Type> Questions() =>
            new[] { typeof(DownloadConfiguration).Assembly, typeof(ConsistentBlocksDownload).Assembly }
                .SelectMany(a => a.GetExportedTypes())
                .Where(t => !t.IsAbstract && t.IsSubclassOf(typeof(DownloadConfiguration)));

        private static PropertyInfo Selection(Type type) => type.GetProperty("CurrentSelection");

        private static string[] Choices(Type type)
        {
            var selection = Selection(type);
            if (selection != null) return Enum.GetNames(selection.PropertyType);
            return typeof(DownloadCheckConfiguration).IsAssignableFrom(type)
                ? new[] { "true", "false" }
                : new string[0];
        }

        public static void List()
        {
            foreach (var type in Questions().OrderBy(t => t.Name))
            {
                var choices = Choices(type);
                var what = choices.Length > 0 ? string.Join(" | ", choices)
                    : typeof(DownloadPasswordConfiguration).IsAssignableFrom(type)
                        ? $"password: TIA_PASSWORD_{type.Name} or TIA_PLC_PASSWORD"
                        : "(no choice)";
                Console.WriteLine($"{type.Name,-44} {what}");
            }
        }

        public static SecureString Password(string question)
        {
            var text = question == null ? null : Environment.GetEnvironmentVariable("TIA_PASSWORD_" + question);
            if (string.IsNullOrEmpty(text)) text = Environment.GetEnvironmentVariable("TIA_PLC_PASSWORD");
            if (string.IsNullOrEmpty(text)) return null;
            var secure = new SecureString();
            foreach (var c in text) secure.AppendChar(c);
            secure.MakeReadOnly();
            return secure;
        }

        /// <summary>A question without an answer keeps TIA's default, and TIA aborts if that will not do.</summary>
        public void Answer(DownloadConfiguration question)
        {
            var type = question.GetType();
            var name = type.Name;

            if (question is DownloadPasswordConfiguration secret)
            {
                var password = Password(name);
                if (password != null) secret.SetPassword(password);
                else open.Add($"{name}: {question.Message} (set TIA_PASSWORD_{name})");
                return;
            }

            if (given.TryGetValue(name, out var choice))
            {
                used.Add(name);
                var selection = Selection(type);
                if (selection != null)
                    selection.SetValue(question, Enum.Parse(selection.PropertyType, choice, true));
                else if (question is DownloadCheckConfiguration check)
                    check.Checked = bool.Parse(choice);
                Console.Error.WriteLine($"answered {name}={choice}: {question.Message}");
                return;
            }

            var choices = Choices(type);
            if (choices.Length == 0) return; // information only
            var hint = name == nameof(StopModules) ? "--allow-stop" : $"--answer {name}=<{string.Join("|", choices)}>";
            open.Add($"{name}: {question.Message} ({hint})");
        }

        public void Report()
        {
            foreach (var line in open.Distinct())
                Console.Error.WriteLine("left at TIA's default: " + line);
            foreach (var name in given.Keys.Where(k => !used.Contains(k)))
                Console.Error.WriteLine($"note: --answer {name} was not asked");
        }
    }
}
