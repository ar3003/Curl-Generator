using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace cUrlGenerator
{
    /// <summary>Converts HTTP requests with text content to Bash curl commands.</summary>
    public static class CurlGenerator
    {
        /// <summary>Generates a command, omitting unreadable content for legacy callers.</summary>
        /// <remarks>Set redactHeaders to mask common authentication headers. URLs and bodies remain visible.</remarks>
        public static string ToCurl(this HttpRequestMessage request, bool includeBody = true, bool pretty = true,
            bool redactHeaders = false)
        {
            var command = StartCommand(request, includeBody, pretty, redactHeaders);
            if (includeBody && request.Content != null)
            {
                string body;
                try
                {
                    body = request.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                }
                catch (Exception)
                {
                    // Preserve the original synchronous fallback for unreadable streams.
                    return command.ToString();
                }
                AppendBody(command, body, pretty);
            }
            return command.ToString();
        }

        /// <summary>Generates a command asynchronously and propagates content read errors.</summary>
        /// <remarks>Set redactHeaders to mask common authentication headers. URLs and bodies remain visible.</remarks>
        public static async Task<string> ToCurlAsync(this HttpRequestMessage request, bool includeBody = true, bool pretty = true,
            bool redactHeaders = false)
        {
            var command = StartCommand(request, includeBody, pretty, redactHeaders);
            if (includeBody && request.Content != null)
            {
                var body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
                AppendBody(command, body, pretty);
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

        private static string Separator(bool pretty)
        {
            // Bash requires LF immediately after the continuation backslash.
            return pretty ? " \\\n  " : " ";
        }

        private static StringBuilder StartCommand(HttpRequestMessage request, bool includeBody, bool pretty,
            bool redactHeaders)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));

            var command = new StringBuilder("curl --globoff -X ");
            command.Append(Quote(request.Method.Method, pretty));
            command.Append(Separator(pretty)).Append("--url ").Append(Quote(request.RequestUri?.ToString() ?? string.Empty, pretty));
            AppendHeaders(command, request.Headers, pretty, redactHeaders);
            if (includeBody && request.Content != null)
                AppendHeaders(command, request.Content.Headers, pretty, redactHeaders);
            return command;
        }

        private static void AppendHeaders(StringBuilder command, HttpHeaders headers, bool pretty,
            bool redactHeaders)
        {
            foreach (var header in headers)
            {
                // Buffering can add Content-Length. Let curl compute the actual byte count.
                if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
                if (redactHeaders && IsSensitive(header.Key))
                {
                    command.Append(Separator(pretty)).Append("-H ").Append(Quote(header.Key + ": [REDACTED]", pretty));
                    continue;
                }

                foreach (var value in header.Value)
                    command.Append(Separator(pretty)).Append("-H ").Append(Quote(header.Key + ": " + value, pretty));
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

        private static void AppendBody(StringBuilder command, string body, bool pretty)
        {
            if (!string.IsNullOrEmpty(body))
                command.Append(Separator(pretty)).Append("--data-raw ").Append(Quote(body, pretty));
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
}
