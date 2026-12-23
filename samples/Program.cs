using System;
using System.Net.Http;
using System.Text;
using cUrlGenerator;

using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.org/items");
request.Content = new StringContent("{\"id\":42}", Encoding.UTF8, "application/json");

// Inspect the request without sending it.
var curl = await request.ToCurlAsync();
Console.WriteLine(curl);
