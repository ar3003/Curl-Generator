using cUrlGenerator;
using System;
using System.Text;
using System.Text.RegularExpressions;

namespace CurlDebugger
{
    internal enum CopyMode { Pretty, Compact, Headers, Redact, PowerShell, Cmd, Preview }

    internal static class Request
    {
        internal static string Build(string name, CopyMode mode, Func<string, string> evaluate)
        {
            if (!Regex.IsMatch(name, @"\A@?[a-zA-Z_]\w*(\.@?[a-zA-Z_]\w*)*\z"))
                throw new InvalidOperationException("Select a variable or a dotted member name, without calls or operators.");

            string Access(string member) => member.StartsWith("Content.", StringComparison.Ordinal) && member.Contains("nestedContent")
                ? "((System.Net.Http.MultipartContent)" + name + ".Content)." + member.Substring(8)
                : name + "." + member;

            string Read(string member) => Decode(evaluate("System.Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(" +
                Access(member) + ")) + \"!\""));

            string Decode(string raw)
            {
                // Refuse truncated debugger output instead of copying a partial request.
                var match = Regex.Match(raw ?? "", "\\A\"([A-Za-z0-9+/]*={0,2})!\"\\z");
                if (!match.Success)
                    throw new InvalidOperationException("Cannot read the complete request. Check the variable, allow debugger function evaluation or try Without Body.");
                return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(match.Groups[1].Value));
            }

            var method = Read("Method.Method");
            var url = Read("RequestUri.AbsoluteUri");
            if (!Regex.IsMatch(url, "^https?://", RegexOptions.IgnoreCase))
                throw new InvalidOperationException("Use an absolute HTTP or HTTPS request URI.");
            var shell = mode == CopyMode.PowerShell ? CurlShell.PowerShell :
                mode == CopyMode.Cmd ? CurlShell.Cmd : CurlShell.Bash;
            var command = new CurlGenerator.Command(shell, mode != CopyMode.Compact, method, url);

            void AddHeaders(string text)
            {
                foreach (var line in Regex.Split(text, @"\r?\n"))
                {
                    if (line.Length == 0 || line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!Regex.IsMatch(line, @"^[\w!#$%&'*+.^_|~-]+:")) throw new InvalidOperationException("Invalid header format.");
                    var hide = mode == CopyMode.Redact && Regex.IsMatch(line,
                        "^(authorization|proxy-authorization|cookie|x-api-key|api-key):", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    command.Add("-H", hide ? line.Split(':')[0] + ": [REDACTED]" : line);
                }
            }

            AddHeaders(Read("Headers.ToString()"));
            if (mode != CopyMode.Headers)
            {
                var empty = evaluate(name + ".Content == null");
                if (empty == "false")
                {
                    string Bytes(string member)
                    {
                        var prefix = "System.Convert.ToBase64String(((System.Net.Http.ByteArrayContent)" + Access(member) + ").";
                        return Decode(evaluate(prefix + "content) + \"!\"") ?? evaluate(prefix + "_content) + \"!\""));
                    }

                    var type = Read("Content.GetType().FullName");
                    if (type == "System.Net.Http.MultipartFormDataContent")
                    {
                        // Only inspect built-in list entries. Never read a file or stream.
                        var list = "Content.nestedContent";
                        var count = evaluate(Access(list) + ".Count");
                        if (string.IsNullOrEmpty(count))
                        {
                            list = "Content._nestedContent";
                            count = evaluate(Access(list) + ".Count");
                        }
                        if (!int.TryParse(count, out int size) || size < 1 || size > 64)
                            throw new InvalidOperationException("Cannot inspect multipart fields. Try Without Body.");
                        for (int i = 0; i < size; i++)
                        {
                            var part = list + "[" + i + "]";
                            var disposition = part + ".Headers.ContentDisposition.";
                            var field = Read(disposition + "Name").Trim('"');
                            var file = Read(disposition + "FileName ?? \"\"").Trim('"');
                            if (file.Length != 0) command.File(field, file, null, null);
                            else if (Read(part + ".GetType().FullName") == "System.Net.Http.StringContent")
                                command.Field(field, Bytes(part));
                            else throw new InvalidOperationException("Unsupported form field. Try Without Body.");
                        }
                    }
                    else if (type == "System.Net.Http.StringContent" || type == "System.Net.Http.FormUrlEncodedContent")
                    {
                        AddHeaders(Read("Content.Headers.ToString()"));
                        command.Add("--data-raw", Bytes("Content"));
                    }
                    else throw new InvalidOperationException("Unsupported request content. Try Without Body.");
                }
                else if (empty != "true") throw new InvalidOperationException("Cannot inspect request content. Try Without Body.");
            }
            return command.ToString();
        }
    }
}
