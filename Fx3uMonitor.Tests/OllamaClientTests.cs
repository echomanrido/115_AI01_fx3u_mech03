using System.Net;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.Tests;

public class OllamaClientTests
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
    public void SupportedModels_ContainsExpectedModels()
    {
        Assert.Equal(
            ["qwen3-coder:latest", "gemma4:e4b", "llama3.2-vision:latest", "gemma3:27b"],
            OllamaApiDefaults.SupportedModels);
        Assert.True(OllamaApiDefaults.IsSupportedModel("gemma4:e4b"));
        Assert.True(OllamaApiDefaults.IsSupportedModel("QWEN3-CODER:LATEST"));
        Assert.False(OllamaApiDefaults.IsSupportedModel("nomic-embed-text:latest"));
    }

    [Fact]
    public void NormalizeBaseUrl_HandlesTrailingSlashAndMissingScheme()
    {
        Assert.Equal("http://127.0.0.1:11434", OllamaClient.NormalizeBaseUrl("http://127.0.0.1:11434/"));
        Assert.Equal("http://127.0.0.1:11434", OllamaClient.NormalizeBaseUrl("127.0.0.1:11434"));
        Assert.Equal("http://127.0.0.1:11434", OllamaClient.NormalizeBaseUrl("  "));
    }

    [Fact]
    public async Task GetTagsAsync_ParsesModelList()
    {
        const string payload = """
            {
              "models": [
                {
                  "name": "gemma4:e4b",
                  "size": 9608350718,
                  "details": {
                    "parameter_size": "4B",
                    "family": "gemma"
                  }
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(payload)));
        using var client = new OllamaClient("http://127.0.0.1:11434/", handler);

        RestApiResult<OllamaTagsResponse> result = await client.GetTagsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:11434/api/tags", handler.LastRequest?.RequestUri?.ToString());
        Assert.NotNull(result.Data);
        Assert.Single(result.Data!.Models);
        Assert.Equal("gemma4:e4b", result.Data.Models[0].Name);
        Assert.Equal("4B", result.Data.Models[0].Details?.ParameterSize);
    }

    [Fact]
    public async Task GenerateAsync_SendsExpectedJsonAndParsesResponse()
    {
        const string responseJson = """
            {
              "model": "gemma4:e4b",
              "response": "五股是新北市結合觀音山與濕地生態的工業重鎮。",
              "done": true,
              "eval_count": 20
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new OllamaClient(handler: handler);

        OllamaGenerateRequest req = OllamaApiDefaults.CreateSampleGenerateRequest("gemma4:e4b");
        RestApiResult<OllamaGenerateResponse> result = await client.GenerateAsync(req);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:11434/api/generate", handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("gemma4:e4b", doc.RootElement.GetProperty("model").GetString());
        Assert.Equal("一句話介紹五股", doc.RootElement.GetProperty("prompt").GetString());
        Assert.False(doc.RootElement.GetProperty("stream").GetBoolean());

        Assert.Equal("五股是新北市結合觀音山與濕地生態的工業重鎮。", result.Data?.Response);
        Assert.True(result.Data?.Done);
    }

    [Fact]
    public async Task ChatAsync_SendsSystemAndUserMessagesAndParsesAssistantReply()
    {
        const string responseJson = """
            {
              "model": "gemma4:e4b",
              "message": {
                "role": "assistant",
                "content": "五股位於新北市西北側，東鄰淡水河、西倚觀音山。"
              },
              "done": true
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new OllamaClient(handler: handler);

        OllamaChatRequest req = OllamaApiDefaults.CreateSampleChatRequest("gemma4:e4b");
        RestApiResult<OllamaChatResponse> result = await client.ChatAsync(req);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:11434/api/chat", handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        JsonElement messages = doc.RootElement.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.False(doc.RootElement.GetProperty("stream").GetBoolean());

        Assert.Equal("assistant", result.Data?.Message?.Role);
        Assert.Contains("五股", result.Data?.Message?.Content);
    }

    [Fact]
    public async Task SendRawAsync_SupportsCustomHttpMethodsAndReportsHttpErrors()
    {
        var handler = new StubHttpMessageHandler(_ =>
            Task.FromResult(JsonResponse("""{"error":"model not found"}""", HttpStatusCode.NotFound)));
        using var client = new OllamaClient(handler: handler);

        RestApiResult result = await client.SendRawAsync(
            HttpMethod.Delete,
            "/api/delete",
            """{"name":"nonexistent:model"}""");

        Assert.False(result.IsSuccess);
        Assert.Equal(404, result.StatusCode);
        Assert.Equal("DELETE", result.RequestMethod);
        Assert.Equal(HttpMethod.Delete, handler.LastRequest?.Method);
        Assert.Contains("model not found", result.RawBody);
    }
}
