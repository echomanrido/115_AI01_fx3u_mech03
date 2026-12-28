using System.Net;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.LmStudio;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.Tests;

public class LmStudioClientTests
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
    public async Task GetModelsAsync_ParsesModelList()
    {
        const string payload = """
            {
              "models": [
                {
                  "key": "google/gemma-4-e4b",
                  "display_name": "Gemma 4 E4B",
                  "type": "llm",
                  "size_bytes": 5368709120,
                  "params_string": "4B"
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(payload)));
        using var client = new LmStudioClient("http://127.0.0.1:1234/", handler);

        RestApiResult<LmStudioModelsResponse> result = await client.GetModelsAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:1234/api/v1/models", handler.LastRequest?.RequestUri?.ToString());
        Assert.Single(result.Data!.Models);
        Assert.Equal("google/gemma-4-e4b", result.Data.Models[0].Key);
    }

    [Fact]
    public async Task ChatAsync_SendsNativePayloadAndExtractsMessageText()
    {
        const string responseJson = """
            {
              "model_instance_id": "google/gemma-4-e4b",
              "output": [
                { "type": "reasoning", "content": "思考中..." },
                { "type": "message", "content": "五股區倚靠觀音山、鄰近淡水河，兼顧產業活力與濕地生態。" }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new LmStudioClient(handler: handler);

        LmStudioChatRequest req = LmStudioDefaults.CreateSampleChatRequest("google/gemma-4-e4b");
        RestApiResult<LmStudioChatResponse> result = await client.ChatAsync(req);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:1234/api/v1/chat", handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("google/gemma-4-e4b", doc.RootElement.GetProperty("model").GetString());
        Assert.Equal("一句話介紹新北市五股區的在地風貌。", doc.RootElement.GetProperty("input").GetString());
        Assert.Equal(8192, doc.RootElement.GetProperty("context_length").GetInt32());
        Assert.Equal(0.7, doc.RootElement.GetProperty("temperature").GetDouble(), 3);

        Assert.Equal("五股區倚靠觀音山、鄰近淡水河，兼顧產業活力與濕地生態。", result.Data?.ExtractMessageText());
    }

    [Fact]
    public async Task ChatCompletionsAsync_SendsOpenAiPayloadAndExtractsAssistantText()
    {
        const string responseJson = """
            {
              "id": "chatcmpl-123",
              "object": "chat.completion",
              "model": "google/gemma-4-e4b",
              "choices": [
                {
                  "index": 0,
                  "message": {
                    "role": "assistant",
                    "content": "五股是結合工業區、觀音山景與二重疏洪道生態的活力之城。"
                  },
                  "finish_reason": "stop"
                }
              ]
            }
            """;

        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new LmStudioClient(handler: handler);

        LmStudioChatCompletionsRequest req = LmStudioDefaults.CreateSampleChatCompletionsRequest("google/gemma-4-e4b");
        RestApiResult<LmStudioChatCompletionsResponse> result = await client.ChatCompletionsAsync(req);

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:1234/v1/chat/completions", handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        JsonElement messages = doc.RootElement.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.False(doc.RootElement.GetProperty("stream").GetBoolean());

        Assert.Contains("五股", result.Data?.ExtractAssistantText());
    }
}
