using System;
using System.Net.Http;
using cUrlGenerator;

internal static class Program
{
    private static void Check(bool success)
    {
        if (!success) throw new Exception("Unexpected curl command.");
    }

    private static void Main()
    {
        using (var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/a?b=1&c=2"))
        {
            request.Headers.Add("X-Test", new[] { "one", "two" });
            request.Content = new StringContent("@file\nO'Brien $HOME");
            var without = "curl --globoff -X 'POST' --url 'https://example.org/a?b=1&c=2' -H 'X-Test: one' -H 'X-Test: two'";
            Check(request.ToCurl(false, pretty: false) == without);
            var formatted = without.Replace(" --url", " \\\n  --url").Replace(" -H", " \\\n  -H");
            Check(request.ToCurl(false) == formatted);
            Check(request.ToCurlAsync(false).GetAwaiter().GetResult() == formatted);
            var compact = request.ToCurl(pretty: false);
            Check(!compact.Contains("\n") && compact.Contains("@file\\nO\\'Brien"));
            var full = CurlGenerator.ToCurl(request);
            Check(full.Contains("Content-Type: text/plain"));
            Check(full.EndsWith(" \\\n  --data-raw '@file\nO'\"'\"'Brien $HOME'"));
            if (Environment.GetEnvironmentVariable("PRINT_CURL") == "1")
            {
                Console.Write(full + "\n" + compact + "\n");
                return;
            }
            Check(full == request.ToCurlAsync().GetAwaiter().GetResult());
            string logged = null;
            Check(request.ToCurlWithLog(x => logged = x) == full && logged == full);
            request.Headers.Add("Authorization", "Bearer example-secret");
            request.Headers.Add("X-Api-Key", "example-secret");
            var masked = request.ToCurlWithLog(x => logged = x, redactHeaders: true);
            Check(masked == logged && masked.Contains("[REDACTED]") && !masked.Contains("example-secret"));
            Check(request.ToCurlAsync(redactHeaders: true).GetAwaiter().GetResult() == masked);
            Check(request.ToCurl().Contains("example-secret"));
        }
        try
        {
            CurlGenerator.ToCurl(null);
            throw new Exception("Expected a null argument error.");
        }
        catch (ArgumentNullException) { }
        Console.WriteLine("Passed on CLR " + Environment.Version);
    }
}
