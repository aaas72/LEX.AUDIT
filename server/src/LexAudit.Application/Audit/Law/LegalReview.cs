using System;
using System.Collections.Generic;
using System.Text.Json;

namespace LexAudit.Application.Audit.Law;

/// <summary>
/// What the law of one country says about one contract. It is stored whole, with the articles,
/// so an old report keeps showing the law that it was based on.
/// </summary>
public sealed class LegalReview
{
    public required string Country { get; init; }
    public required string LibraryVersion { get; init; }
    public required string CheckedOn { get; init; }

    /// <summary>Null when the user left it out or has not signed yet.</summary>
    public DateOnly? SignedOn { get; init; }

    /// <summary>The field of law, or null when only the general rules cover this type of contract.</summary>
    public string? Field { get; init; }
    public Coverage? Coverage { get; init; }
    public required List<LegalFinding> Findings { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this);

    public static LegalReview? FromJson(string? json) =>
        string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<LegalReview>(json);
}

public sealed class LegalFinding
{
    public required string Code { get; init; }
    public required LegalEffect Effect { get; init; }

    /// <summary>Empty, like the quote, when the finding is about the contract as a whole.</summary>
    public string ClauseId { get; init; } = string.Empty;
    public string FactCode { get; init; } = string.Empty;
    public string Quote { get; init; } = string.Empty;
    public required string Title { get; init; }
    public required string Reason { get; init; }
    public string Condition { get; init; } = string.Empty;

    /// <summary>The quote or the number could not be confirmed, so the rule may not fit the clause.</summary>
    public bool NeedsReview { get; set; }

    /// <summary>A licensed lawyer has approved the rule itself.</summary>
    public bool Approved { get; init; }
    public required List<LegalCitation> Citations { get; init; }
}

/// <param name="Text">The official wording, in the language of the law.</param>
/// <param name="Since">The day from which this wording applies. Null in reports from before it was recorded.</param>
/// <param name="SignedEarlier">The contract was signed before that day, so an older text may apply to it.</param>
public sealed record LegalCitation(
    string Law, string LawNumber, string Article, List<string> Text, string Url, DateOnly? Since = null, bool SignedEarlier = false);
