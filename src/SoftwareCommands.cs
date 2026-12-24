using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Siemens.Engineering;
using Siemens.Engineering.Compiler;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.ExternalSources;

namespace OpennessCli
{
    internal static class SoftwareCommands
    {
        public static int Objects(Session session, Args args)
        {
            var kind = Kind.Of(args[0]);
            var action = args.Need(1, "list, export or import");
            var scope = Scope.Of(Plc.Find(session.Project, args.Get("device")).Software, args.Get("unit"));

            switch (action)
            {
                case "list":
                    var listed = Matching(kind.List(scope), args.Get("name")).ToList();
                    foreach (var item in listed) Console.WriteLine($"{item.Path,-48} {item.Detail}".TrimEnd());
                    Reply.Data = listed.Select(i => new Dictionary<string, object>(i.Facts)
                        { { "name", i.Name }, { "folder", i.Folder } }).ToList();
                    return 0;

                case "export":
                    {
                    var format = args.Get("format", "xml");
                    if (format != "xml" && format != "sd") throw new UsageException("--format is xml or sd");
                    return Export(kind.List(scope), args.Get("name"), Path.GetFullPath(args.Need(2, "directory")),
                        format == "sd");
                }

                case "import":
                {
                    var files = Expand(args.Rest(2), args.Get("folder", ""));
                    var failed = ImportAll(files, f => kind.Import(scope, f.Folder, f.File));
                    if (failed < files.Count) session.Changed();
                    return failed == 0 ? 0 : 1;
                }

                default:
                    throw new UsageException($"{args[0]} list|export|import");
            }
        }

        internal static IEnumerable<Item> Matching(IEnumerable<Item> items, string wildcard)
        {
            if (wildcard == null) return items;
            var pattern = "^" + Regex.Escape(wildcard).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
            return items.Where(i => Regex.IsMatch(i.Name, pattern, RegexOptions.IgnoreCase));
        }

        private static int Export(IEnumerable<Item> items, string wildcard, string root, bool documents)
        {
            int done = 0, failed = 0;
            var written = new List<string>();
            Reply.Data = written;
            foreach (var item in Matching(items, wildcard).ToList())
            {
                var folder = item.Folder.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries)
                    .Aggregate(root, (path, part) => Path.Combine(path, FileName(part)));
                Directory.CreateDirectory(folder);
                if (documents)
                {
                    if (ExportDocuments(item, new DirectoryInfo(folder), written)) done++;
                    else failed++;
                    continue;
                }

                var file = new FileInfo(Path.Combine(folder, FileName(item.Name) + ".xml"));
                var temporary = new FileInfo(file.FullName + ".tmp");
                try
                {
                    // Openness refuses to overwrite; keep the old file unless the export succeeds.
                    temporary.Delete();
                    item.Export(temporary);
                    file.Delete();
                    File.Move(temporary.FullName, file.FullName);
                    Console.WriteLine(file.FullName);
                    written.Add(file.FullName);
                    done++;
                }
                catch (EngineeringException e)
                {
                    Console.Error.WriteLine($"failed: {item.Path}: {e.Message.Trim()}");
                    failed++;
                }
            }
            Console.Error.WriteLine($"{done} exported, {failed} failed");
            return failed == 0 ? 0 : 1;
        }

        private static bool ExportDocuments(Item item, DirectoryInfo folder, List<string> written)
        {
            if (item.ExportDocuments == null)
                throw new UsageException("--format sd exports blocks and types only");
            // Exported aside first, so a failed export keeps the files already there.
            var temporary = folder.CreateSubdirectory("~" + Guid.NewGuid().ToString("N"));
            try
            {
                var result = item.ExportDocuments(temporary, FileName(item.Name));
                if (result.State == DocumentResultState.Failure)
                {
                    var why = string.Join("; ", result.Messages.Select(m => m.Message));
                    Console.Error.WriteLine($"failed: {item.Path}: {why}");
                    return false;
                }

                foreach (var exported in temporary.GetFiles())
                {
                    var target = Path.Combine(folder.FullName, exported.Name);
                    File.Delete(target);
                    exported.MoveTo(target);
                    Console.WriteLine(target);
                    written.Add(target);
                }
                return true;
            }
            catch (EngineeringException e)
            {
                Console.Error.WriteLine($"failed: {item.Path}: {e.Message.Trim()}");
                return false;
            }
            finally
            {
                temporary.Delete(true);
            }
        }

        internal static string FileName(string name) =>
            string.Concat(name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        internal sealed class ImportFile
        {
            public FileInfo File;
            public string Folder;
        }

        /// <summary>Files as given; a directory contributes its XML and SimaticSD files, subdirectories becoming groups.</summary>
        internal static List<ImportFile> Expand(IReadOnlyList<string> paths, string folder)
        {
            if (paths.Count == 0) throw new UsageException("missing files to import");
            var files = new List<ImportFile>();
            foreach (var path in paths.Select(Path.GetFullPath))
            {
                if (Directory.Exists(path))
                {
                    var root = path.TrimEnd('\\', '/');
                    foreach (var file in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories)
                        .Where(f => f.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                                    f.EndsWith(".s7dcl", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(f => f))
                    {
                        var relative = Path.GetDirectoryName(file).Substring(root.Length).Trim('\\', '/');
                        files.Add(new ImportFile
                        {
                            File = new FileInfo(file),
                            Folder = string.Join("/", new[] { folder, relative }.Where(p => p.Length > 0))
                        });
                    }
                }
                else if (File.Exists(path)) files.Add(new ImportFile { File = new FileInfo(path), Folder = folder });
                else throw new FileNotFoundException("Not found: " + path);
            }
            return files;
        }

        /// <summary>Retries while something succeeds, so dependencies need no ordering. Returns failures.</summary>
        internal static int ImportAll(List<ImportFile> files, Action<ImportFile> import)
        {
            var pending = files.ToList();
            var errors = new Dictionary<ImportFile, string>();
            bool progress;
            do
            {
                progress = false;
                foreach (var source in pending.ToList())
                {
                    try
                    {
                        import(source);
                        pending.Remove(source);
                        progress = true;
                        Console.WriteLine("imported " + source.File.FullName);
                    }
                    catch (Exception e) when (e is EngineeringException || e is ImportFailedException)
                    {
                        errors[source] = e.Message.Trim();
                    }
                }
            } while (progress && pending.Count > 0);

            foreach (var source in pending)
                Console.Error.WriteLine($"failed: {source.File.FullName}: {errors[source]}");
            Console.Error.WriteLine($"{files.Count - pending.Count} imported, {pending.Count} failed");
            Reply.Data = new
            {
                imported = files.Except(pending).Select(f => f.File.FullName).ToList(),
                failed = pending.Select(f => new { file = f.File.FullName, error = errors[f] }).ToList()
            };
            return pending.Count;
        }

        public static int Source(Session session, Args args)
        {
            var action = args.Need(1, "import or export");
            var software = Plc.Find(session.Project, args.Get("device")).Software;
            var scope = Scope.Of(software, args.Get("unit"));
            var group = scope.Sources;

            if (action == "import")
            {
                var paths = args.Rest(2).Select(Path.GetFullPath).ToList();
                if (paths.Count == 0) throw new UsageException("missing source files");
                var missing = paths.FirstOrDefault(p => !File.Exists(p));
                if (missing != null) throw new FileNotFoundException("Not found: " + missing);

                // In the order given: a source must come after the sources it depends on.
                foreach (var path in paths)
                {
                    var name = Path.GetFileName(path);
                    group.ExternalSources.Find(name)?.Delete();
                    var source = group.ExternalSources.CreateFromFile(name, path);
                    try
                    {
                        source.GenerateBlocksFromSource(GenerateBlockOption.None);
                        Console.WriteLine("generated from " + path);
                    }
                    finally
                    {
                        if (!args.Has("keep")) source.Delete();
                    }
                }
                session.Changed();
                return 0;
            }

            if (action == "export")
            {
                var file = new FileInfo(Path.GetFullPath(args.Need(2, "output file")));
                var names = args.Rest(3);
                if (names.Count == 0) throw new UsageException("missing block or type names");

                var known = Kind.Of("blocks").List(scope).Concat(Kind.Of("types").List(scope)).ToList();
                var selected = names.Select(n =>
                    known.FirstOrDefault(i => string.Equals(i.Name, n, StringComparison.OrdinalIgnoreCase))?.Source
                    ?? throw new InvalidOperationException($"No block or type '{n}'")).ToList();

                file.Directory.Create();
                var temporary = new FileInfo(Path.Combine(file.DirectoryName, "~" + Guid.NewGuid().ToString("N") + file.Extension));
                group.GenerateSource(selected, temporary,
                    args.Has("with-deps") ? GenerateOptions.WithDependencies : GenerateOptions.None);
                file.Delete();
                File.Move(temporary.FullName, file.FullName);
                Console.WriteLine(file.FullName);
                return 0;
            }

            throw new UsageException("source import|export");
        }

        public static int Units(Session session, Args args)
        {
            if (args.Need(1, "list") != "list") throw new UsageException("units list");
            var software = Plc.Find(session.Project, args.Get("device")).Software;
            var names = Scope.Units(software).Select(u => u.Name).ToList();
            foreach (var name in names) Console.WriteLine(name);
            Reply.Data = names;
            return 0;
        }

        public static int Compile(Session session, Args args)
        {
            var plc = Plc.Find(session.Project, args.Get("device"));
            var target = args.Has("hardware")
                ? plc.Device.GetService<ICompilable>()
                : plc.Software.GetService<ICompilable>();
            if (target == null) throw new InvalidOperationException("This object cannot be compiled");

            var result = target.Compile();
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
            session.Changed();
            return result.ErrorCount == 0 ? 0 : 1;
        }

        private static void Print(CompilerResultMessageComposition messages, int depth, List<object> all)
        {
            foreach (var message in messages)
            {
                var text = string.Join(" ", new[] { message.Path, message.Description }.Where(s => !string.IsNullOrEmpty(s)));
                if (text.Length > 0)
                {
                    Console.WriteLine($"{new string(' ', depth * 2)}{message.State}: {text}");
                    all.Add(new { state = message.State.ToString(), text, depth });
                }
                Print(message.Messages, depth + 1, all);
            }
        }
    }
}
