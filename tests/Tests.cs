using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using OpennessCli;

/// <summary>Logic that needs the installed Openness assemblies at most, never a running TIA Portal.</summary>
internal static class Tests
{
    private static int Main()
    {
        Program.LoadOpennessOnDemand();
        return Run();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run()
    {
        var tests = new (string Name, Action Body)[]
        {
            ("args: words, options and flags", () =>
            {
                var a = new Args(new[] { "blocks", "export", "out", "-p", "x.ap21", "--ui", "--name", "M*" });
                Equal("blocks export out", string.Join(" ", a.Rest(0)));
                Equal("x.ap21", a.Get("project"));
                Equal("M*", a.Get("name"));
                True(a.Has("ui"));
                Equal(null, a[3]);
            }),
            ("args: --answer repeats, others keep the last value", () =>
            {
                var a = new Args(new[] { "--answer", "A=1", "--answer", "B=2", "--mode", "x", "--mode", "y" });
                Equal("A=1|B=2", string.Join("|", a.All("answer")));
                Equal("y", a.Get("mode"));
                Equal(0, a.All("target").Count());
            }),
            ("args: an option without its value is refused", () =>
                Throws<UsageException>(() => new Args(new[] { "download", "--mode" }))),
            ("tokenize: quotes group and backslashes stay", () =>
                Equal(@"source|import|C:\a b\x.scl|",
                    string.Join("|", Args.Tokenize("source  import \"C:\\a b\\x.scl\" \"\"")))),
            ("tokenize: unbalanced quotes are refused", () =>
                Throws<UsageException>(() => Args.Tokenize("a \"b"))),

            ("name filter: wildcards, whole name, any case", () =>
            {
                var items = new[] { "Motor", "Motor_DB", "Pump.1", "PumpX1" }
                    .Select(n => new Item { Folder = "", Name = n }).ToList();
                Func<string, string> match = w =>
                    string.Join(",", SoftwareCommands.Matching(items, w).Select(i => i.Name));
                Equal("Motor", match("motor"));
                Equal("Motor,Motor_DB", match("Motor*"));
                Equal("Pump.1", match("Pump.?"));
                Equal(4, SoftwareCommands.Matching(items, null).Count());
            }),
            ("item path joins folder and name", () =>
            {
                Equal("Main", new Item { Folder = "", Name = "Main" }.Path);
                Equal("A/B/Main", new Item { Folder = "A/B", Name = "Main" }.Path);
            }),
            ("file name: characters Windows refuses are replaced", () =>
                Equal("a_b_c_d", SoftwareCommands.FileName("a/b:c\"d"))),

            ("import list: a directory becomes group folders", () => InTemporaryFolder(root =>
            {
                Directory.CreateDirectory(Path.Combine(root, "Drives"));
                foreach (var name in new[] { "b.xml", "a.s7dcl", "a.s7res", "note.txt", @"Drives\m.xml" })
                    File.WriteAllText(Path.Combine(root, name), "");
                var files = SoftwareCommands.Expand(new[] { root }, "Top");
                Equal("a.s7dcl:Top,b.xml:Top,m.xml:Top/Drives",
                    string.Join(",", files.Select(f => f.File.Name + ":" + f.Folder).OrderBy(s => s)));
            })),
            ("import list: a missing path is refused", () =>
                Throws<FileNotFoundException>(() => SoftwareCommands.Expand(new[] { @"C:\no\such.xml" }, ""))),
            ("import: retries until dependencies are there", () =>
            {
                var files = Files("instance", "block", "type");
                var done = new List<string>();
                var failed = SoftwareCommands.ImportAll(files, f =>
                {
                    var needs = f.File.Name == "instance" ? "block" : f.File.Name == "block" ? "type" : null;
                    if (needs != null && !done.Contains(needs)) throw new ImportFailedException("needs " + needs);
                    done.Add(f.File.Name);
                });
                Equal(0, failed);
                Equal("type,block,instance", string.Join(",", done));
            }),
            ("import: stops when nothing more succeeds", () =>
                Equal(1, SoftwareCommands.ImportAll(Files("good", "bad"), f =>
                {
                    if (f.File.Name == "bad") throw new ImportFailedException("broken");
                }))),

            ("answers: valid choices in any case", () =>
                new Answers(new Args(new[] { "--answer", "stopmodules=stopall", "--answer", "DowngradeTargetDevice=true" }))),
            ("answers: unknown question, choice or form is refused", () =>
            {
                foreach (var bad in new[] { "Nope=1", "StopModules=Maybe", "StopModules", "DowngradeTargetDevice=yes" })
                    Throws<UsageException>(() => new Answers(new Args(new[] { "--answer", bad })));
            }),
            ("password: the question's variable, else the common one", () =>
            {
                Environment.SetEnvironmentVariable("TIA_PLC_PASSWORD", "common");
                Environment.SetEnvironmentVariable("TIA_PASSWORD_BlockBindingPassword", "own");
                try
                {
                    Equal("own", Plain(Answers.Password("BlockBindingPassword")));
                    Equal("common", Plain(Answers.Password("ModuleReadAccessPassword")));
                    Environment.SetEnvironmentVariable("TIA_PLC_PASSWORD", null);
                    Equal(null, Answers.Password(null));
                }
                finally
                {
                    Environment.SetEnvironmentVariable("TIA_PLC_PASSWORD", null);
                    Environment.SetEnvironmentVariable("TIA_PASSWORD_BlockBindingPassword", null);
                }
            }),

            ("exit code: help 0, wrong usage 2, without starting TIA", () =>
            {
                Equal(0, Cli.Run(new[] { "help" }));
                Equal(2, Cli.Run(new string[0]));
                Equal(2, Cli.Run(new[] { "bogus" }));
                Equal(2, Cli.Run(new[] { "download", "--mode", "m", "--interface", "i" }));
                Equal(2, Cli.Run(new[] { "download", "--answer", "Nope=1", "--yes" }));
            }),
            ("shell: comments skipped, session options refused, stops at first failure", () =>
            {
                var input = Console.In;
                try
                {
                    Console.SetIn(new StringReader("# comment\n\nexit\nbogus\n"));
                    Equal(0, Cli.Run(new[] { "shell" }));
                    Console.SetIn(new StringReader("info --ui\n"));
                    Equal(2, Cli.Run(new[] { "shell" }));
                }
                finally { Console.SetIn(input); }
            })
        };

        var failed = 0;
        var output = Console.Out;
        var errors = Console.Error;
        foreach (var test in tests)
        {
            string failure = null;
            // The code under test prints; only the test's own result should show.
            Console.SetOut(TextWriter.Null);
            Console.SetError(TextWriter.Null);
            try { test.Body(); }
            catch (Exception e) { failure = e.Message; failed++; }
            finally
            {
                Console.SetOut(output);
                Console.SetError(errors);
            }
            Console.WriteLine(failure == null ? "ok    " + test.Name : "FAIL  " + test.Name + ": " + failure);
        }

        Console.WriteLine($"{tests.Length - failed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static List<SoftwareCommands.ImportFile> Files(params string[] names) =>
        names.Select(n => new SoftwareCommands.ImportFile { File = new FileInfo(n), Folder = "" }).ToList();

    private static string Plain(System.Security.SecureString value) => new NetworkCredential("", value).Password;

    private static void InTemporaryFolder(Action<string> body)
    {
        var folder = Path.Combine(Path.GetTempPath(), "tia-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try { body(folder); }
        finally { Directory.Delete(folder, true); }
    }

    private static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"expected '{expected}', got '{actual}'");
    }

    private static void True(bool value)
    {
        if (!value) throw new Exception("expected true");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception("expected " + typeof(T).Name);
    }
}
