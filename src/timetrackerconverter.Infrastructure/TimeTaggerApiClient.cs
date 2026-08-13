namespace timetrackerconverter.Infrastructure;

using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using timetrackerconverter.Core.Domain;
using timetrackerconverter.Core.Interfaces;

public class TimeTaggerApiClient : ITimeTaggerClient
{
    private readonly HttpClient _httpClient;
    private readonly string _apiToken;

    public TimeTaggerApiClient(IOptions<TimeTaggerOptions> options, IHostEnvironment env)
    {
        _apiToken = options.Value.ApiToken;
        var baseUrl = options.Value.BaseUrl.TrimEnd('/');

        // For development with self-signed certs, bypass certificate validation
        HttpClientHandler handler = new();
        if (env.IsDevelopment())
        {
            handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
        }

        _httpClient = new HttpClient(handler) { BaseAddress = new Uri($"{baseUrl}/api/v2/") };
    }

    public async Task<string> GetVersionAsync()
    {
        using (var request = new HttpRequestMessage(HttpMethod.Get, "version"))
        {
            request.Headers.Add("authtoken", _apiToken);
            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync();
            return content;
        }
    }

    public async Task<TimeTaggerResponse> PutRecordsAsync(IEnumerable<TimeTaggerRecord> records)
    {
        var recordList = records.ToList();
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var json = JsonSerializer.Serialize(recordList.Select(r => new
        {
            r.Key,
            r.T1,
            r.T2,
            r.Ds,
            r.Mt,
            r.St
        }), options);

        using (var request = new HttpRequestMessage(HttpMethod.Put, "records"))
        {
            request.Headers.Add("authtoken", _apiToken);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            var responseContent = await response.Content.ReadAsStringAsync();
            var jsonDoc = JsonDocument.Parse(responseContent);
            var root = jsonDoc.RootElement;

            var result = new TimeTaggerResponse();

            if (root.TryGetProperty("accepted", out var accepted))
            {
                foreach (var item in accepted.EnumerateArray())
                {
                    var key = item.GetString();
                    if (key != null)
                        result.Accepted[key] = true;
                }
            }

            if (root.TryGetProperty("failed", out var failed))
            {
                foreach (var item in failed.EnumerateArray())
                {
                    var key = item.GetString();
                    if (key != null)
                        result.Failed[key] = true;
                }
            }

            if (root.TryGetProperty("errors", out var errors))
            {
                foreach (var item in errors.EnumerateArray())
                {
                    if (item.TryGetProperty("key", out var keyElem) && item.TryGetProperty("message", out var msgElem))
                    {
                        var key = keyElem.GetString();
                        var message = msgElem.GetString();
                        if (key != null)
                            result.Errors[key] = message ?? "";
                    }
                }
            }

            return result;
        }
    }
}
