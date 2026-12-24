using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace OpennessCli
{
    /// <summary>The structured result of the running command, for programs driving 'serve'.</summary>
    internal static class Reply
    {
        public static object Data;
    }

    /// <summary>
    /// 'shell' for programs: each request line is a JSON array of words, each reply one line holding
    /// the exit code, what the command printed and its structured result.
    /// </summary>
    internal static class Serve
    {
        /// <summary>Starts every reply line, so that stray output cannot be taken for one.</summary>
        public const char Marker = '\u001e';

        public static void Run(TextReader input, TextWriter replies, Func<Args, int> execute, Func<Exception, int> report)
        {
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var console = (Console.Out, Console.Error);
            string line;
            while ((line = input.ReadLine()) != null)
            {
                if (line.Trim().Length == 0) continue;

                var output = new StringWriter();
                var errors = new StringWriter();
                Console.SetOut(output);
                Console.SetError(errors);
                Reply.Data = null;
                int code;
                try
                {
                    code = execute(new Args(json.Deserialize<List<string>>(line)));
                }
                catch (Exception e)
                {
                    code = report(e);
                }
                finally
                {
                    Console.SetOut(console.Item1);
                    Console.SetError(console.Item2);
                }

                replies.WriteLine(Marker + json.Serialize(new Dictionary<string, object>
                {
                    { "code", code },
                    { "out", output.ToString() },
                    { "err", errors.ToString() },
                    { "data", Reply.Data }
                }));
                replies.Flush();
            }
        }

        public static void RunOnStandardStreams(Func<Args, int> execute, Func<Exception, int> report)
        {
            var utf8 = new UTF8Encoding(false);
            using (var input = new StreamReader(Console.OpenStandardInput(), utf8))
            using (var replies = new StreamWriter(Console.OpenStandardOutput(), utf8))
                Run(input, replies, execute, report);
        }
    }
}
