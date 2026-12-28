using System.Net;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.Gemini;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.Tests;

public class GeminiClientTests
{
    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _handler;

        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }

        public StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        {
            _handler = handler;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return await _handler(request);
        }
    }

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    [Fact]
    public async Task ListModelsAsync_AppendsApiKeyAndParsesModels()
    {
        const string payload = """
            {
              "models": [
                {
                  "name": "models/gemini-3.8-flash",
                  "displayName": "Gemini 3.8 Flash",
                  "supportedGenerationMethods": ["generateContent"]
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(payload)));
        using var client = new GeminiClient("https://generativelanguage.googleapis.com", "TEST-KEY", handler);

        RestApiResult<GeminiModelsResponse> result = await client.ListModelsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models?key=TEST-KEY",
            handler.LastRequest?.RequestUri?.ToString());
        Assert.Contains("key=***", result.RequestUrl);
        Assert.Single(result.Data!.Models);
        Assert.Equal("gemini-3.8-flash", result.Data.Models[0].ShortName);
    }

    [Fact]
    public async Task GenerateContentAsync_PostsPayloadAndExtractsText()
    {
        const string responseJson = """
            {
              "candidates": [
                {
                  "content": {
                    "role": "model",
                    "parts": [
                      { "text": "五股區倚靠觀音山、鄰近淡水河，兼顧產業與生態。" }
                    ]
                  },
                  "finishReason": "STOP"
                }
              ],
              "modelVersion": "gemini-3.8-flash"
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new GeminiClient(apiKey: "TEST-KEY", handler: handler);

        GeminiGenerateRequest req = GeminiDefaults.CreateSampleGenerateRequest("一句話介紹五股");
        RestApiResult<GeminiGenerateResponse> result = await client.GenerateContentAsync("gemini-3.8-flash", req);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-3.8-flash:generateContent?key=TEST-KEY",
            handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        string? text = doc.RootElement
            .GetProperty("contents")[0]
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();
        Assert.Equal("一句話介紹五股", text);
        Assert.Equal("五股區倚靠觀音山、鄰近淡水河，兼顧產業與生態。", result.Data?.ExtractText());
    }

    [Fact]
    public void BuildGenerateContentEndpoint_StripsModelsPrefix()
    {
        Assert.Equal(
            "/v1beta/models/gemini-3.8-flash:generateContent",
            GeminiDefaults.BuildGenerateContentEndpoint("models/gemini-3.8-flash"));
        Assert.Equal(
            "/v1beta/models/gemini-3.8-flash:generateContent",
            GeminiDefaults.BuildGenerateContentEndpoint("  "));
    }

    [Fact]
    public void ReadEnvFileValue_ParsesKeyIgnoringCommentsAndQuotes()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"gemini_test_{Guid.NewGuid():N}.env");
        try
        {
            File.WriteAllText(tempFile, """
                # comment line
                OTHER_KEY=foo
                GEMINI_API_KEY="TEST-ENV-KEY-123"
                """);

            Assert.Equal("TEST-ENV-KEY-123", GeminiDefaults.ReadEnvFileValue(tempFile, "GEMINI_API_KEY"));
            Assert.Null(GeminiDefaults.ReadEnvFileValue(tempFile, "MISSING_KEY"));
        }
        finally
        {
            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }
        }
    }
}
