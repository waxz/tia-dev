using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OpennessCli
{
    internal sealed class UsageException : Exception
    {
        public UsageException(string message) : base(message) { }
    }

    /// <summary>A command line split into words and --options.</summary>
    internal sealed class Args
    {
        // Options that take no value. Everything else that starts with "-" consumes the next word.
        private static readonly HashSet<string> Flags = new HashSet<string>
        {
            "ui", "save", "no-save", "yes", "allow-stop", "no-start", "hardware", "software", "changes",
            "keep", "with-deps", "upgrade", "trust-plc", "list-answers", "help"
        };

        private readonly List<string> words = new List<string>();
        private readonly Dictionary<string, string> options = new Dictionary<string, string>();

        public Args(IEnumerable<string> argv)
        {
            var list = argv.ToList();
            for (var i = 0; i < list.Count; i++)
            {
                var word = list[i];
                if (word == "-p") word = "--project";
                if (word == "-h") word = "--help";

                if (!word.StartsWith("--", StringComparison.Ordinal))
                {
                    words.Add(word);
                    continue;
                }

                var name = word.Substring(2);
                if (Flags.Contains(name)) options[name] = "";
                else if (i + 1 >= list.Count) throw new UsageException($"--{name} needs a value");
                else if (name == "answer" && options.ContainsKey(name)) options[name] += "\n" + list[++i];
                else options[name] = list[++i];
            }
        }

        public int Count => words.Count;
        public string this[int index] => index < words.Count ? words[index] : null;
        public IReadOnlyList<string> Rest(int from) => words.Skip(from).ToList();
        public IEnumerable<string> OptionNames => options.Keys;
        public bool Has(string name) => options.ContainsKey(name);
        public string Get(string name, string fallback = null) =>
            options.TryGetValue(name, out var value) ? value : fallback;

        public string Need(int index, string what) =>
            this[index] ?? throw new UsageException($"missing {what}");

        /// <summary>Every value of a repeatable option.</summary>
        public IEnumerable<string> All(string name) => Get(name)?.Split('\n') ?? new string[0];

        public string NeedOption(string name) =>
            Get(name) ?? throw new UsageException($"missing --{name}");

        /// <summary>Splits a shell line into words; double quotes group, backslashes stay literal.</summary>
        public static List<string> Tokenize(string line)
        {
            var result = new List<string>();
            var word = new StringBuilder();
            bool quoted = false, any = false;
            foreach (var c in line)
            {
                if (c == '"') { quoted = !quoted; any = true; }
                else if (char.IsWhiteSpace(c) && !quoted)
                {
                    if (any) result.Add(word.ToString());
                    word.Clear();
                    any = false;
                }
                else { word.Append(c); any = true; }
            }
            if (quoted) throw new UsageException("unbalanced quotes");
            if (any) result.Add(word.ToString());
            return result;
        }
    }
}
