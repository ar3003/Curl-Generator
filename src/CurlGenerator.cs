using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace cUrlGenerator
{
    /// <summary>Shell used to run curl.</summary>
    public enum CurlShell
    {
        /// <summary>Bash on Linux, macOS or Git Bash.</summary>
        Bash,
        /// <summary>PowerShell 7.3+ on Windows with standard native argument passing.</summary>
        PowerShell,
        /// <summary>Interactive Windows Command Prompt with delayed expansion off.</summary>
        Cmd
    }

    /// <summary>Converts HTTP requests to curl without sending them.</summary>
    public static class CurlGenerator
    {
        /// <summary>Generates a Bash command, omitting unreadable text for legacy callers.</summary>
        public static string ToCurl(this HttpRequestMessage request, bool includeBody = true, bool pretty = true,
            bool redactHeaders = false)
            => ToCurl(request, CurlShell.Bash, includeBody, pretty, redactHeaders);

        /// <summary>Generates a shell command. Supply a trusted local path for each multipart file.</summary>
        public static string ToCurl(this HttpRequestMessage request, CurlShell shell, bool includeBody = true,
            bool pretty = true, bool redactHeaders = false, Func<HttpContent, string> filePath = null)
            => Generate(request, shell, includeBody, pretty, redactHeaders, filePath, true).GetAwaiter().GetResult();

        /// <summary>Generates a Bash command asynchronously and propagates read errors.</summary>
        public static Task<string> ToCurlAsync(this HttpRequestMessage request, bool includeBody = true, bool pretty = true,
            bool redactHeaders = false)
            => ToCurlAsync(request, CurlShell.Bash, includeBody, pretty, redactHeaders);

        /// <summary>Generates a command asynchronously without opening multipart files.</summary>
        public static Task<string> ToCurlAsync(this HttpRequestMessage request, CurlShell shell, bool includeBody = true,
            bool pretty = true, bool redactHeaders = false, Func<HttpContent, string> filePath = null)
            => Generate(request, shell, includeBody, pretty, redactHeaders, filePath, false);

        private static async Task<string> Generate(HttpRequestMessage request, CurlShell shell, bool includeBody,
            bool pretty, bool redact, Func<HttpContent, string> path, bool tolerateReadError)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var command = new Command(shell, pretty, request.Method.Method, request.RequestUri?.ToString() ?? "");
            AppendHeaders(command, request.Headers, redact);
            var content = includeBody ? request.Content : null;
            if (content is MultipartFormDataContent form)
            {
                // curl creates its own boundary. Never serialize the whole multipart payload.
                foreach (var part in form)
                {
                    var disposition = part.Headers.ContentDisposition;
                    var field = disposition?.Name?.Trim('"');
                    var file = disposition?.FileNameStar ?? disposition?.FileName;
                    if (file != null)
                        command.File(field, file.Trim('"'), path?.Invoke(part), part.Headers.ContentType?.MediaType);
                    else if (part is StringContent)
                        command.Field(field, await part.ReadAsStringAsync().ConfigureAwait(false));
                    else
                        throw new NotSupportedException("Use StringContent or a named multipart file.");
                }
            }
            else if (content is MultipartContent)
                throw new NotSupportedException("Only multipart/form-data is supported.");
            else if (content != null)
            {
                AppendHeaders(command, content.Headers, redact);
                string body;
                try { body = await content.ReadAsStringAsync().ConfigureAwait(false); }
                catch (Exception) when (tolerateReadError) { return command.ToString(); }
                if (!string.IsNullOrEmpty(body)) command.Add("--data-raw", body);
            }
            return command.ToString();
        }

        /// <summary>Returns the command and optionally logs it, including sensitive values.</summary>
        /// <remarks>Set redactHeaders to mask common authentication headers. URLs and bodies remain visible.</remarks>
        public static string ToCurlWithLog(this HttpRequestMessage request, Action<string> logger = null, bool pretty = true,
            bool redactHeaders = false)
        {
            var command = request.ToCurl(pretty: pretty, redactHeaders: redactHeaders);
            logger?.Invoke(command);
            return command;
        }

        private static void AppendHeaders(Command command, HttpHeaders headers, bool redact)
        {
            foreach (var header in headers)
            {
                if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
                if (redact && IsSensitive(header.Key)) command.Add("-H", header.Key + ": [REDACTED]");
                else foreach (var value in header.Value) command.Add("-H", header.Key + ": " + value);
            }
        }

        private static bool IsSensitive(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "authorization":
                case "proxy-authorization":
                case "cookie":
                case "x-api-key":
                case "api-key":
                    return true;
                default:
                    return false;
            }
        }

        internal sealed class Command
        {
            private readonly StringBuilder text;
            private readonly CurlShell shell;
            private readonly bool pretty;
            private readonly string separator;

            internal Command(CurlShell shell, bool pretty, string method, string url)
            {
                this.shell = shell;
                this.pretty = pretty;
                string continuation;
                switch (shell)
                {
                    case CurlShell.Bash: continuation = "\\"; break;
                    case CurlShell.PowerShell: continuation = "\x60"; break;
                    case CurlShell.Cmd: continuation = "^"; break;
                    default: throw new ArgumentOutOfRangeException(nameof(shell));
                }
                separator = pretty ? " " + continuation + "\n  " : " ";
                text = new StringBuilder(shell == CurlShell.Bash ? "curl" : "curl.exe");
                text.Append(" --globoff -X ").Append(Escape(method));
                Add("--url", url);
            }

            internal void Add(string option, string value)
                => text.Append(separator).Append(option).Append(' ').Append(Escape(value));

            private static string FieldName(string name)
            {
                if (string.IsNullOrEmpty(name) || Regex.IsMatch(name, "[=;\"\\r\\n]"))
                    throw new NotSupportedException("Invalid multipart field name.");
                return name;
            }

            internal void Field(string name, string value) => Add("--form-string", FieldName(name) + "=" + value);

            internal void File(string name, string filename, string path, string media)
            {
                if (string.IsNullOrWhiteSpace(path)) path = "REPLACE_WITH_FILE_PATH";
                if (Regex.IsMatch(filename + path, "[\"\\r\\n]") ||
                    (media != null && !Regex.IsMatch(media, @"\A[\w.+-]+/[\w.+-]+\z")))
                    throw new NotSupportedException("Unsupported multipart file metadata.");
                var spec = FieldName(name) + "=@\"" + path.Replace("\\", "\\\\") +
                    "\";filename=\"" + filename.Replace("\\", "\\\\") + "\"";
                Add("-F", media == null ? spec : spec + ";type=" + media);
            }

            private string Escape(string value)
            {
                if (shell == CurlShell.Bash) return Quote(value, pretty);
                if (value.Contains("\0")) throw new NotSupportedException("NUL is not supported.");
                if (shell == CurlShell.PowerShell)
                {
                    if (Regex.IsMatch(value, "[\u2018-\u201b]") || (!pretty && Regex.IsMatch(value, @"[\r\n]")))
                        throw new NotSupportedException("Use Bash for smart quotes or compact multiline values.");
                    return "'" + value.Replace("'", "''") + "'";
                }
                // Quote for the Windows argv parser, then protect metacharacters from cmd.exe.
                if (Regex.IsMatch(value, @"[%!\r\n]"))
                    throw new NotSupportedException("Use Bash or PowerShell for %, ! or multiline values.");
                var arg = Regex.Replace(value, "(\\\\*)(\"|\\z)", m =>
                    m.Groups[1].Value + m.Groups[1].Value + (m.Groups[2].Length == 0 ? "" : "\\\""));
                return Regex.Replace("\"" + arg + "\"", "[\"^&|<>()]", "^$0");
            }

            public override string ToString() => text.ToString();
        }

        // End the single-quoted string around each literal apostrophe.
        private static string Quote(string value, bool pretty)
        {
            if (value.IndexOf('\0') >= 0)
                throw new NotSupportedException("Shell arguments cannot contain NUL characters.");
            if (!pretty && (value.Contains("\n") || value.Contains("\r")))
                return "$'" + value.Replace("\\", "\\\\").Replace("'", "\\'")
                    .Replace("\r", "\\r").Replace("\n", "\\n") + "'";

            return "'" + value.Replace("'", "'\"'\"'") + "'";
        }
    }

    /// <summary>Converts a single literal Bash curl command to C# without executing it.</summary>
    public static class CurlParser
    {
        private static FormatException Invalid() => new FormatException(
            "Expected one HTTP(S) curl command. Use literal arguments, headers and inline data only.");

        private static List<string> Tokens(string input)
        {
            if (string.IsNullOrWhiteSpace(input) || input.Contains("\0")) throw Invalid();
            var words = new List<string>();
            var word = new StringBuilder();
            char quote = '\0';
            bool started = false;
            input = input.Trim().Replace("\\\r\n", "\\\n");
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (quote != '\0' && c == quote) { quote = '\0'; continue; }
                if (quote != '\'')
                {
                    if (c == '\\')
                    {
                        if (++i == input.Length) throw Invalid();
                        c = input[i];
                        if (c == '\n') continue;
                        if (quote == '"' && "\\\"$\x60".IndexOf(c) < 0) word.Append('\\');
                    }
                    else if (c == '$' || c == '\x60') throw Invalid();
                    else if (quote == '\0')
                    {
                        if (c == '\'' || c == '"') { quote = c; started = true; continue; }
                        if (";&|<>()\r\n".IndexOf(c) >= 0) throw Invalid();
                        if (char.IsWhiteSpace(c))
                        {
                            if (started) words.Add(word.ToString());
                            word.Clear();
                            started = false;
                            continue;
                        }
                    }
                }
                started = true;
                word.Append(c);
            }
            if (quote != '\0') throw Invalid();
            if (started) words.Add(word.ToString());
            return words;
        }

        private static string Literal(string value)
        {
            var result = new StringBuilder("\"");
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') result.Append('\\').Append(c);
                else if (c < 32 || c > 126) result.Append("\\u").Append(((int)c).ToString("x4"));
                else result.Append(c);
            }
            return result.Append('"').ToString();
        }

        /// <summary>Returns C# statements for an unsent request. Unsupported options throw FormatException.</summary>
        public static string ToCSharp(string input)
        {
            var words = Tokens(input);
            if (words.Count < 2 || (words[0] != "curl" && words[0] != "curl.exe")) throw Invalid();
            string url = null, method = null, body = null;
            var headers = new List<string>();
            var fields = new List<string>();
            for (int i = 1; i < words.Count; i++)
            {
                string option = words[i];
                if (option == "--globoff" || option == "-g" || option == "--compressed" || option == "--location" || option == "-L")
                    continue; // Transport options have no equivalent on HttpRequestMessage.
                if (option.StartsWith("-", StringComparison.Ordinal))
                {
                    if (++i == words.Count) throw Invalid();
                    string value = words[i];
                    switch (option)
                    {
                        case "-X": case "--request":
                            if (!Regex.IsMatch(value, @"\A[A-Za-z0-9_-]+\z")) throw Invalid();
                            method = value;
                            break;
                        case "--url": if (url != null) throw Invalid(); url = value; break;
                        case "-H": case "--header": headers.Add(value); break;
                        case "-b": case "--cookie":
                            if (!value.Contains("=")) throw Invalid();
                            headers.Add("Cookie: " + value);
                            break;
                        case "-u": case "--user":
                            if (!value.Contains(":")) throw Invalid();
                            headers.Add("Authorization: Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(value)));
                            break;
                        case "-F": case "--form": case "--form-string":
                            int equals = value.IndexOf('=');
                            if (equals < 1 || Regex.IsMatch(value.Substring(0, equals), "[\"\\r\\n]")) throw Invalid();
                            string data = value.Substring(equals + 1);
                            if (option != "--form-string" && Regex.IsMatch(data, @"^[@<]|;")) throw Invalid();
                            fields.Add("((System.Net.Http.MultipartFormDataContent)request.Content).Add(" +
                                "new System.Net.Http.StringContent(" + Literal(data) + "), " +
                                Literal(value.Substring(0, equals)) + ");");
                            break;
                        case "-d": case "--data": case "--data-binary": case "--data-raw":
                            if (option != "--data-raw" && value.StartsWith("@", StringComparison.Ordinal)) throw Invalid();
                            body = body == null ? value : body + "&" + value;
                            break;
                        default: throw Invalid();
                    }
                }
                else if (url == null) url = option;
                else throw Invalid();
            }
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri) || (uri.Scheme != "https" && uri.Scheme != "http"))
                throw Invalid();
            var code = new StringBuilder("var request = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(");
            code.Append(Literal(method ?? (body == null && fields.Count == 0 ? "GET" : "POST"))).Append("), ").Append(Literal(url)).AppendLine(");");
            var content = new StringBuilder();
            bool typed = false;
            foreach (var header in headers)
            {
                if (!Regex.IsMatch(header, @"\A[A-Za-z0-9_.-]+:[^\r\n]*\z")) throw Invalid();
                int split = header.IndexOf(':');
                string key = header.Substring(0, split);
                if (key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
                bool isContent = key.StartsWith("Content-", StringComparison.OrdinalIgnoreCase);
                if (key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)) typed = true;
                (isContent ? content : code).Append(isContent ? "request.Content" : "request")
                    .Append(".Headers.TryAddWithoutValidation(").Append(Literal(key)).Append(", ")
                    .Append(Literal(header.Substring(split + 1).Trim())).AppendLine(");");
            }
            if (fields.Count != 0)
            {
                if (body != null || content.Length != 0) throw Invalid();
                code.AppendLine("request.Content = new System.Net.Http.MultipartFormDataContent();");
                foreach (var field in fields) code.AppendLine(field);
            }
            else if (body != null || content.Length != 0)
            {
                code.Append("request.Content = new System.Net.Http.StringContent(").Append(Literal(body ?? ""))
                    .AppendLine(", System.Text.Encoding.UTF8);");
                code.AppendLine("request.Content.Headers.ContentType = null;");
                if (!typed && body != null)
                    code.AppendLine("request.Content.Headers.TryAddWithoutValidation(\"Content-Type\", \"application/x-www-form-urlencoded\");");
                code.Append(content);
            }
            return code.ToString();
        }
    }
}
