
using System.Net.Http.Json;
using System.Threading.Tasks;
using System;
using System.Net.Http;

var url = "http://localhost:5021/api/orders/13/status";

using var client = new HttpClient();

async Task SendRequest(string admin, string status)
{
    try
    {
        var response = await client.PatchAsJsonAsync(
            url,
            new { status }
        );

        Console.WriteLine(
            $"{admin}: HTTP {(int)response.StatusCode} - {status}"
        );

        var content = await response.Content.ReadAsStringAsync();
        Console.WriteLine(content);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{admin}: {ex.Message}");
    }
}

var requestA = SendRequest("Admin A", "Confirmed");
var requestB = SendRequest("Admin B", "Cancelled");

await Task.WhenAll(requestA, requestB);
