using System;
using System.Net.Http;
using System.Text;
using System.Collections.Generic;

internal static class Program
{
    private static void Main()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/items?x=1&y=2");
        request.Headers.Add("Authorization", "Bearer demo");
        request.Content = new StringContent("{\"name\":\"O'Brien $HOME\"}", Encoding.UTF8, "application/json");
        using var upload = new HttpRequestMessage(HttpMethod.Post, "https://example.org/upload");
        upload.Content = new MultipartFormDataContent
        {
            { new StringContent("@literal"), "note" },
            { new ByteArrayContent(new byte[] { 0, 1 }), "file", "demo.bin" }
        };
        using var form = new HttpRequestMessage(HttpMethod.Post, "https://example.org/form");
        form.Content = new FormUrlEncodedContent(new Dictionary<string, string> { { "q", "hello world" } });
        if (System.Diagnostics.Debugger.IsAttached)
            System.Diagnostics.Debugger.Break(); // Break here
        Console.WriteLine(request.Method);
        Console.WriteLine(upload.Method);
        Console.WriteLine(form.Method);
    }
}
