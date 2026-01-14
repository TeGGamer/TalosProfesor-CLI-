using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using CLIProfessor.Domain.Interfaces;
using Microsoft.Extensions.Configuration;
using Polly;
using Polly.Retry;

namespace CLIProfessor.Infrastructure.Services;

public class OpenAIService : ILLMService
{
    private readonly string _apiKey;
    private readonly HttpClient _httpClient;
    private readonly AsyncRetryPolicy<HttpResponseMessage> _retryPolicy;
    private readonly string _model;
    private readonly string _embeddingModel;

    public OpenAIService(IConfiguration configuration)
    {
        _apiKey = configuration["OpenAI:ApiKey"] ?? throw new ArgumentNullException("OpenAI:ApiKey");
        _model = configuration["OpenAI:Model"] ?? "gpt-4o-mini";
        _embeddingModel = configuration["OpenAI:EmbeddingModel"] ?? "text-embedding-3-small";
        
        _httpClient = new HttpClient();
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        _retryPolicy = Policy
            .HandleResult<HttpResponseMessage>(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests || 
                                                    r.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable ||
                                                    r.StatusCode == System.Net.HttpStatusCode.InternalServerError)
            .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
    }

    public async Task<string> GenerateContentAsync(string prompt)
    {
        var url = "https://api.openai.com/v1/chat/completions";

        var requestBody = new
        {
            model = _model,
            messages = new[]
            {
                new { role = "user", content = prompt }
            },
            temperature = 0.7
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _retryPolicy.ExecuteAsync(() => _httpClient.PostAsync(url, content));
        
        if (!response.IsSuccessStatusCode)
        {
             var error = await response.Content.ReadAsStringAsync();
             Console.WriteLine($"OpenAI Content Error: {response.StatusCode} - {error}");
             throw new HttpRequestException($"OpenAI Content Error: {response.StatusCode} - {error}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);

        try 
        {
            return doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? "No response text found.";
        }
        catch
        {
            return "Error parsing OpenAI response.";
        }
    }

    public async Task<float[]> GenerateEmbeddingAsync(string text)
    {
        var url = "https://api.openai.com/v1/embeddings";

        var requestBody = new
        {
            model = _embeddingModel,
            input = text
        };

        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _retryPolicy.ExecuteAsync(() => _httpClient.PostAsync(url, content));

        if (!response.IsSuccessStatusCode)
        {
             var error = await response.Content.ReadAsStringAsync();
             Console.WriteLine($"OpenAI Embedding Error: {response.StatusCode} - {error}");
             throw new HttpRequestException($"OpenAI Embedding Error: {response.StatusCode} - {error}");
        }

        var responseJson = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(responseJson);

        try
        {
            var values = doc.RootElement
                .GetProperty("data")[0]
                .GetProperty("embedding");

            var floatArray = new float[values.GetArrayLength()];
            int i = 0;
            foreach (var val in values.EnumerateArray())
            {
                floatArray[i++] = val.GetSingle();
            }
            return floatArray;
        }
        catch
        {
            return Array.Empty<float>();
        }
    }
}
