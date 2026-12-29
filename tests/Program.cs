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
        using (var message = new HttpRequestMessage(HttpMethod.Post, "https://example.org/form?a=1&b=2"))
        {
            message.Content = new StringContent("{\"name\":\"O'Brien $HOME\"}");
            var ps = message.ToCurl(CurlShell.PowerShell);
            Check(ps.Contains("O''Brien") && ps.StartsWith("curl.exe") && ps.Contains("\x60\n"));
            var cmd = message.ToCurl(CurlShell.Cmd);
            Check(cmd.Contains("^&") && cmd.Contains("^\n") && cmd.StartsWith("curl.exe"));
            Check(CurlParser.ToCSharp(message.ToCurl()).Contains("O'Brien $HOME"));
            message.Content = new FormUrlEncodedContent(new[] {
                new System.Collections.Generic.KeyValuePair<string,string>("q", "hello world") });
            Check(message.ToCurl().Contains("q=hello+world"));
            var payload = new System.IO.MemoryStream(new byte[] { 1, 2, 3 });
            message.Content = new MultipartFormDataContent
            {
                { new StringContent("@literal"), "note" },
                { new StreamContent(payload), "file", "demo.bin" }
            };
            var form = message.ToCurl();
            Check(form.Contains("--form-string 'note=@literal'") && form.Contains("REPLACE_WITH_FILE_PATH"));
            Check(!form.Contains("boundary") && !message.ToCurl(false).Contains("file"));
            Check(message.ToCurlAsync(CurlShell.Bash, filePath: _ => "my file.bin").GetAwaiter().GetResult()
                .Contains("@\"my file.bin\"") && payload.Position == 0);
            message.Content = new StringContent("%PATH%");
            try { message.ToCurl(CurlShell.Cmd); throw new Exception("Unsafe CMD expansion"); }
            catch (NotSupportedException) { }
        }
        Check(CurlParser.ToCSharp("curl https://example.org -d 'x=1' -d y=2").Contains("x=1&y=2"));
        Check(CurlParser.ToCSharp("curl https://example.org -F q=test").Contains("MultipartFormDataContent"));
        foreach (var bad in new[] { "curl https://example.org; echo x", "curl -d @file https://example.org",
            "curl https://example.org -K file", "curl 'https://example.org", "curl $(echo x)", "curl file:///demo", "curl https://example.org -F file=@data" })
        {
            try { CurlParser.ToCSharp(bad); throw new Exception("Unexpected parse success"); }
            catch (FormatException) { }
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
