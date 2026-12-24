using System;
using System.Net.Http;
using System.Text;

internal static class Program
{
    private static void Main()
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/items?x=1&y=2");
        request.Headers.Add("Authorization", "Bearer demo");
        request.Content = new StringContent("{\"name\":\"O'Brien $HOME\"}\n", Encoding.UTF8, "application/json");
        if (System.Diagnostics.Debugger.IsAttached)
            System.Diagnostics.Debugger.Break(); // Break here
        Console.WriteLine(request.Method);
    }
}
