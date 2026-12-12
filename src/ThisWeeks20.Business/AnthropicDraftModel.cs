using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

namespace ThisWeeks20.Business;

/// <summary>Calls Claude through the official Anthropic SDK. The API key stays on the server.</summary>
public sealed class AnthropicDraftModel : IDraftModel
{
    public const string DefaultModel = "claude-opus-5-5";

    private readonly AnthropicClient _client;
    private readonly string _model;

    public AnthropicDraftModel(string apiKey, string? model = null)
    {
        _client = new AnthropicClient { ApiKey = apiKey };
        _model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
    }

    private static readonly Dictionary<string, JsonElement> Schema = new()
    {
        ["type"] = JsonSerializer.SerializeToElement("object"),
        ["properties"] = JsonSerializer.SerializeToElement(new
        {
            subject = new { type = "string" },
            body = new { type = "string" },
        }),
        ["required"] = JsonSerializer.SerializeToElement(new[] { "subject", "body" }),
        ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
    };

    public async Task<string?> CompleteAsync(string system, string user, CancellationToken cancellationToken)
    {
        var response = await _client.Messages.Create(new MessageCreateParams
        {
            Model = _model,
            MaxTokens = 4000,
            System = system,
            Messages = [new UserMessageParam { Content = user }],
            // A short email doesn't need deep reasoning.
            OutputConfig = new OutputConfig
            {
                Effort = Effort.Low,
                Format = new JsonOutputFormat { Schema = Schema },
            },
        }, cancellationToken);

        // Genuine success only: a finished turn with text. Refusals, max_tokens cut-offs etc. return null.
        if (response.StopReason != "end_turn") return null;
        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
