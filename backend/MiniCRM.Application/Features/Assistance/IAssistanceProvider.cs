namespace MiniCRM.Application.Features.Assistance;

public enum AssistanceKind { Summary, Draft }

public sealed record AssistanceExcerpt(string Category, string Text);
public sealed record AssistancePrompt(AssistanceKind Kind, string Language, string? Instruction,
    IReadOnlyList<AssistanceExcerpt> Excerpts);
public sealed record ProviderSuggestion(string? Text, long InputTokens, long OutputTokens, bool Refused = false);

public interface IAssistanceProvider
{
    bool Available { get; }
    Task<ProviderSuggestion> SuggestAsync(AssistancePrompt prompt, CancellationToken ct);
}
