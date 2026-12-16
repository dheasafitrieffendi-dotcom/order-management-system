
using System.Net.Http.Json;

var url = "http://localhost:5021/api/orders";

using var client = new HttpClient();

const string idempotencyKey = "concurrent-create-test-001";

var requestBody = new
{
    customerId = 501,
    shippingAddress = "Bandung",
    items = new[]
    {
        new
        {
            productId = 2,
            quantity = 1
        }
    }
};

async Task CreateOrder(string admin)
{
    using var request = new HttpRequestMessage(HttpMethod.Post, url);

    request.Headers.Add("Idempotency-Key", idempotencyKey);
    request.Content = JsonContent.Create(requestBody);

    try
    {
        var response = await client.SendAsync(request);
        var content = await response.Content.ReadAsStringAsync();

        Console.WriteLine($"{admin}: HTTP {(int)response.StatusCode}");
        Console.WriteLine(content);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{admin}: {ex.Message}");
    }
}

var requestA = CreateOrder("Admin A");
var requestB = CreateOrder("Admin B");

await Task.WhenAll(requestA, requestB);
