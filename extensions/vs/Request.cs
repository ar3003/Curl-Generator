using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CurlDebugger
{
    internal enum CopyMode { Pretty, Compact, Headers, Redact }

    internal static class Request
    {
        internal static string Build(string name, CopyMode mode, Func<string, string> evaluate)
        {
            if (!Regex.IsMatch(name, @"\A@?[a-zA-Z_]\w*(\.@?[a-zA-Z_]\w*)*\z"))
                throw new InvalidOperationException("Select a variable or a dotted member name, without calls or operators.");

            string Read(string member) => Decode(evaluate("System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(" +
                name + "." + member + ")) + \"!\""));

            string Decode(string raw)
            {
                // Refuse truncated debugger output instead of copying a partial request.
                var match = Regex.Match(raw ?? "", "\\A\"([A-Za-z0-9+/]*={0,2})!\"\\z");
                if (!match.Success)
                    throw new InvalidOperationException("Cannot read the complete request. Check the variable, allow debugger function evaluation or try Without Body.");
                return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(match.Groups[1].Value));
            }

            string Quote(string value)
            {
                if (value.Contains("\0")) throw new InvalidOperationException("NUL characters cannot be copied to a shell command.");
                if (mode == CopyMode.Compact && (value.Contains("\n") || value.Contains("\r")))
                    return "$'" + value.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", "\\r").Replace("\n", "\\n") + "'";
                return "'" + value.Replace("'", "'\"'\"'") + "'";
            }

            var method = Read("Method.Method");
            var url = Read("RequestUri.AbsoluteUri");
            if (!Regex.IsMatch(url, "^https?://", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("Use an absolute HTTP or HTTPS request URI.");
            var parts = new List<string> { "curl --globoff -X " + Quote(method), "--url " + Quote(url) };

            void AddHeaders(string text)
            {
                foreach (var line in Regex.Split(text, @"\r?\n"))
                {
                    if (line.Length == 0 || line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Regex.IsMatch(line, @"^[\w!#$%&'*+.^_|~-]+:")) throw new InvalidOperationException("Invalid header format.");
                    var hide = mode == CopyMode.Redact && Regex.IsMatch(line,
                        "^(authorization|proxy-authorization|cookie|x-api-key|api-key):", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    parts.Add("-H " + Quote(hide ? line.Split(':')[0] + ": [REDACTED]" : line));
                }
            }

            AddHeaders(Read("Headers.ToString()"));
            if (mode != CopyMode.Headers)
            {
                var empty = evaluate(name + ".Content == null");
                if (empty == "false")
                {
                    if (Read("Content.GetType().FullName") != "System.Net.Http.StringContent")
                        throw new InvalidOperationException("Only StringContent is supported. Choose Without Body for other content types.");
                    AddHeaders(Read("Content.Headers.ToString()"));
                    // Evaluating Task.Result can require suspended threads on .NET Framework.
                    // Only inspect the in-memory byte array of exact StringContent instances.
                    var prefix = "System.Convert.ToBase64String(((System.Net.Http.ByteArrayContent)" + name + ".Content).";
                    var bytes = evaluate(prefix + "content) + \"!\"") ?? evaluate(prefix + "_content) + \"!\"");
                    parts.Add("--data-raw " + Quote(Decode(bytes)));
                }
                else if (empty != "true") throw new InvalidOperationException("Cannot inspect request content. Try Without Body.");
            }
            return string.Join(mode == CopyMode.Compact ? " " : " \\\n  ", parts);
        }
    }
}
