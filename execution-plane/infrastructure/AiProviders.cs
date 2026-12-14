using System.Net.Http.Json;
using System.Text.Json;
using EodbFactory.Domain;
using Microsoft.Extensions.Options;

namespace EodbFactory.Infrastructure;

public sealed class AiOptions
{
    public string Provider { get; set; } = "Mock";
    public bool AllowExternalSourceTransmission { get; set; }
    public bool AllowMockFallback { get; set; }
    public decimal InputUsdPerThousand { get; set; }
    public decimal OutputUsdPerThousand { get; set; }
    public ProviderOptions OpenAI { get; set; } = new();
    public ProviderOptions Anthropic { get; set; } = new();
}

public sealed class ProviderOptions
{
    public string BaseUrl { get; set; } = "";
    public string Model { get; set; } = "";
    public string ApiKey { get; set; } = "";
}

public sealed class AiGate
{
    private readonly SemaphoreSlim _gate = new(4, 4);

    public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            return await action();
        }
        finally
        {
            _gate.Release();
        }
    }
}

public sealed class MockAIModelProvider : IAIModelProvider
{
    public string Name => "Mock";

    public Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken)
    {
        var text = "Advisory narrative only. Structured output from factory tools is authoritative and must be cited with project, path, and symbol.";
        return Task.FromResult(new AIResponse
        {
            Text = text,
            Provider = Name,
            Model = "mock-deterministic",
            InputTokens = Math.Max(1, request.UserPrompt.Length / 4),
            OutputTokens = Math.Max(1, text.Length / 4),
            EstimatedCostUsd = 0
        });
    }
}

public sealed class OpenAiChatProvider : IAIModelProvider
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;

    public OpenAiChatProvider(HttpClient http, IOptions<AiOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public string Name => "OpenAI";

    public async Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.OpenAI.ApiKey))
        {
            throw new InvalidOperationException("OpenAI API key is not configured.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, _options.OpenAI.BaseUrl.TrimEnd('/') + "/chat/completions");
        message.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.OpenAI.ApiKey);
        message.Content = JsonContent.Create(new
        {
            model = _options.OpenAI.Model,
            max_tokens = request.MaxTokens,
            messages = new object[]
            {
                new { role = "system", content = request.SystemPrompt },
                new { role = "user", content = request.UserPrompt }
            }
        });
        using var response = await _http.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"OpenAI returned {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(body);
        var text = document.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        var usage = document.RootElement.TryGetProperty("usage", out var usageElement) ? usageElement : default;
        var input = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("prompt_tokens", out var prompt) ? prompt.GetInt32() : request.UserPrompt.Length / 4;
        var output = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("completion_tokens", out var completion) ? completion.GetInt32() : text.Length / 4;
        return new AIResponse
        {
            Text = text,
            Provider = Name,
            Model = _options.OpenAI.Model,
            InputTokens = input,
            OutputTokens = output,
            EstimatedCostUsd = Cost(_options, input, output)
        };
    }

    internal static decimal Cost(AiOptions options, int input, int output) =>
        (options.InputUsdPerThousand * input / 1000m) + (options.OutputUsdPerThousand * output / 1000m);
}

public sealed class AnthropicMessagesProvider : IAIModelProvider
{
    private readonly HttpClient _http;
    private readonly AiOptions _options;

    public AnthropicMessagesProvider(HttpClient http, IOptions<AiOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public string Name => "Anthropic";

    public async Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Anthropic.ApiKey))
        {
            throw new InvalidOperationException("Anthropic API key is not configured.");
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, _options.Anthropic.BaseUrl.TrimEnd('/') + "/messages");
        message.Headers.Add("x-api-key", _options.Anthropic.ApiKey);
        message.Headers.Add("anthropic-version", "2023-06-01");
        message.Content = JsonContent.Create(new
        {
            model = _options.Anthropic.Model,
            max_tokens = request.MaxTokens,
            system = request.SystemPrompt,
            messages = new[] { new { role = "user", content = request.UserPrompt } }
        });
        using var response = await _http.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Anthropic returned {(int)response.StatusCode}.");
        }

        using var document = JsonDocument.Parse(body);
        var text = document.RootElement.GetProperty("content")[0].GetProperty("text").GetString() ?? "";
        var input = document.RootElement.GetProperty("usage").GetProperty("input_tokens").GetInt32();
        var output = document.RootElement.GetProperty("usage").GetProperty("output_tokens").GetInt32();
        return new AIResponse
        {
            Text = text,
            Provider = Name,
            Model = _options.Anthropic.Model,
            InputTokens = input,
            OutputTokens = output,
            EstimatedCostUsd = OpenAiChatProvider.Cost(_options, input, output)
        };
    }
}

public sealed class ResilientModelProvider : IAIModelProvider
{
    private readonly IAIModelProvider _primary;
    private readonly MockAIModelProvider _mock;
    private readonly AiOptions _options;
    private readonly AiGate _gate;

    public ResilientModelProvider(IOptions<AiOptions> options, MockAIModelProvider mock, OpenAiChatProvider openAi, AnthropicMessagesProvider anthropic, AiGate gate)
    {
        _options = options.Value;
        _mock = mock;
        _gate = gate;
        _primary = _options.Provider.ToLowerInvariant() switch
        {
            "openai" => openAi,
            "anthropic" => anthropic,
            _ => mock
        };
    }

    public string Name => _primary.Name;

    public async Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken)
    {
        if (request.ContainsSourceCode && !_options.AllowExternalSourceTransmission && _primary.Name != "Mock")
        {
            throw new InvalidOperationException("Sending source code to an external model is disabled.");
        }

        Exception? last = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                return await _gate.RunAsync(() => _primary.GenerateAsync(request, cancellationToken), cancellationToken);
            }
            catch (Exception ex) when (attempt < 3 && ex is HttpRequestException or TimeoutException)
            {
                last = ex;
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), cancellationToken);
            }
            catch (Exception ex)
            {
                last = ex;
                break;
            }
        }

        if (_options.AllowMockFallback && _primary.Name != "Mock")
        {
            var fallback = await _mock.GenerateAsync(request, cancellationToken);
            fallback.UsedFallback = true;
            return fallback;
        }

        throw last ?? new InvalidOperationException("The model provider failed.");
    }
}
