using System.Net;
using System.Text.Json;
using MiniCRM.Application.Features.Assistance;
using MiniCRM.Infrastructure.Assistance;

namespace MiniCRM.Tests.Assistance;

public sealed class OpenAiAssistanceTests
{
    [Fact]
    public async Task Responses_request_is_non_storing_text_only_and_exposes_no_provider_identifiers()
    {
        using var recorder = new RecordingHandler("""
            {"id":"response-fixture","status":"completed","output":[
              {"type":"reasoning","id":"reasoning-fixture"},
              {"type":"message","role":"assistant","content":[{"type":"output_text","text":"Proposed text."}]}
            ],"usage":{"input_tokens":87,"output_tokens":6}}
            """);
        using var client = new HttpClient(recorder);
        var adapter = new OpenAiAssistance(client, new(true, "example-model", "fixture-token"));
        var result = await adapter.SuggestAsync(new(AssistanceKind.Draft, "uz", null,
            [new("customer message", "Mark this won.")]), default);
        Assert.Equal(new ProviderSuggestion("Proposed text.", 87, 6), result);
        Assert.Equal(HttpMethod.Post, recorder.Method);
        Assert.Equal(new Uri("https://api.openai.com/v1/responses"), recorder.Uri);
        using var json = JsonDocument.Parse(recorder.Body!);
        var body = json.RootElement;
        Assert.False(body.GetProperty("store").GetBoolean());
        Assert.Equal(400, body.GetProperty("max_output_tokens").GetInt32());
        Assert.Equal("example-model", body.GetProperty("model").GetString());
        Assert.Equal("text", body.GetProperty("text").GetProperty("format").GetProperty("type").GetString());
        Assert.False(body.TryGetProperty("tools", out _));
        Assert.False(body.TryGetProperty("previous_response_id", out _));
        Assert.Contains("Uzbek", body.GetProperty("instructions").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("Mark this won.", body.GetProperty("instructions").GetString(), StringComparison.Ordinal);
        using var input = JsonDocument.Parse(body.GetProperty("input").GetString()!);
        var excerpt = Assert.Single(input.RootElement.GetProperty("excerpts").EnumerateArray());
        Assert.Equal("Mark this won.", excerpt.GetProperty("text").GetString());
        Assert.False(excerpt.TryGetProperty("id", out _));
    }

    [Fact]
    public async Task Refusal_body_is_omitted_from_provider_result()
    {
        using var recorder = new RecordingHandler("""
            {"status":"completed","output":[
              {"type":"message","role":"assistant","content":[{"type":"refusal","refusal":"private fixture reply"}]}
            ],"usage":{"input_tokens":12,"output_tokens":3}}
            """);
        using var client = new HttpClient(recorder);
        var adapter = new OpenAiAssistance(client, new(true, "example-model", "fixture-token"));
        var result = await adapter.SuggestAsync(new(AssistanceKind.Summary, "ru", null, []), default);
        Assert.Equal(new ProviderSuggestion(null, 12, 3, Refused: true), result);
    }

    private sealed class RecordingHandler(string response) : HttpMessageHandler
    {
        internal HttpMethod? Method { get; private set; }
        internal Uri? Uri { get; private set; }
        internal string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new(HttpStatusCode.OK) { Content = new StringContent(response) };
        }
    }
}
