using System.Net;
using System.Text;
using System.Text.Json;
using Fx3uMonitor.AnythingLlm;
using Fx3uMonitor.Ollama;

namespace Fx3uMonitor.Tests;

public class AnythingLlmClientTests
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
    public async Task CheckAuthAsync_SendsBearerHeaderAndParsesResponse()
    {
        const string payload = """{"authenticated":true,"scopes":["full"],"workspaces":null}""";
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(payload)));
        using var client = new AnythingLlmClient("http://127.0.0.1:3001", "TEST-KEY", handler);

        RestApiResult<AnythingLlmAuthResponse> result = await client.CheckAuthAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Get, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:3001/api/v1/auth", handler.LastRequest?.RequestUri?.ToString());
        Assert.Equal("Bearer", handler.LastRequest?.Headers.Authorization?.Scheme);
        Assert.Equal("TEST-KEY", handler.LastRequest?.Headers.Authorization?.Parameter);
        Assert.True(result.Data?.Authenticated);
        Assert.Contains("full", result.Data!.Scopes!);
    }

    [Fact]
    public async Task GetWorkspacesAsync_ParsesWorkspaceList()
    {
        const string payload = """
            {
              "workspaces": [
                { "id": 1, "name": "ai_test", "slug": "ai_test" }
              ]
            }
            """;
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(payload)));
        using var client = new AnythingLlmClient(handler: handler);

        RestApiResult<AnythingLlmWorkspacesResponse> result = await client.GetWorkspacesAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("http://127.0.0.1:3001/api/v1/workspaces", handler.LastRequest?.RequestUri?.ToString());
        Assert.Single(result.Data!.Workspaces);
        Assert.Equal("ai_test", result.Data.Workspaces[0].Slug);
    }

    [Fact]
    public async Task ChatAsync_SendsExpectedPayloadToWorkspaceEndpoint()
    {
        const string responseJson = """
            {
              "id": "abc-123",
              "type": "textResponse",
              "close": true,
              "error": null,
              "chatId": 42,
              "textResponse": "AI stands for Artificial Intelligence."
            }
            """;
        var handler = new StubHttpMessageHandler(_ => Task.FromResult(JsonResponse(responseJson)));
        using var client = new AnythingLlmClient(handler: handler);

        RestApiResult<AnythingLlmChatResponse> result = await client.ChatAsync(
            "ai_test",
            AnythingLlmDefaults.CreateSampleChatRequest());

        Assert.True(result.IsSuccess);
        Assert.Equal(HttpMethod.Post, handler.LastRequest?.Method);
        Assert.Equal("http://127.0.0.1:3001/api/v1/workspace/ai_test/chat", handler.LastRequest?.RequestUri?.ToString());

        using JsonDocument doc = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("What is AI?", doc.RootElement.GetProperty("message").GetString());
        Assert.Equal("chat", doc.RootElement.GetProperty("mode").GetString());

        Assert.Equal("AI stands for Artificial Intelligence.", result.Data?.TextResponse);
        Assert.Equal(42, result.Data?.ChatId);
    }

    [Fact]
    public void BuildChatEndpoint_TrimsAndDefaultsWorkspace()
    {
        Assert.Equal("/api/v1/workspace/ai_test/chat", AnythingLlmDefaults.BuildChatEndpoint("  ai_test "));
        Assert.Equal("/api/v1/workspace/ai_test/chat", AnythingLlmDefaults.BuildChatEndpoint(""));
    }
}
