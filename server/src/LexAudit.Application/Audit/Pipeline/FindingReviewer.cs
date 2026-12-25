using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Audit.Law;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>
/// Asks the model to argue against every high finding with the clause in front of it.
/// A finding that does not hold up stays in the report, marked for a lawyer to review.
/// </summary>
public class FindingReviewer(Playbook playbook)
{
    private static readonly object Schema = JsonSchema.Object(
        ("reviews", JsonSchema.List(JsonSchema.Object(("id", JsonSchema.Text), ("supported", JsonSchema.Flag)))));

    public async Task ReviewAsync(
        ModelClient model, IReadOnlyList<AuditFinding> findings, IReadOnlyList<Clause> clauses, UserRole role, CancellationToken ct)
    {
        var byId = clauses.ToDictionary(c => c.Id);
        var high = findings
            .Where(f => f.RiskLevel >= RiskLevel.High && !f.NeedsReview && playbook.Find(f.RuleCode) != null)
            .Select((finding, i) => (Id: $"F{i + 1}", Finding: finding))
            .ToList();
        if (high.Count == 0) return;

        var answer = await model.AskAsync<Answer>(
            $"""
            You are a skeptical lawyer. The user's role in the contract is: {role}.
            Each claim says that a clause states a certain fact that harms the user. Look for reasons why it does not: an exception in the clause, a fact that harms the other side instead, or wording that says something else.
            supported: true only if the clause clearly states the fact and it harms the user. Return every id once.
            """,
            new
            {
                claims = high.Select(h => new
                {
                    h.Id,
                    fact = playbook.Find(h.Finding.RuleCode)!.Meaning,
                    quote = h.Finding.VerbatimQuote,
                    clause = byId[h.Finding.ClauseId].Text
                })
            }, Schema, ct);

        var supported = answer.Reviews.Where(r => r.Supported).Select(r => r.Id).ToHashSet();
        foreach (var (id, finding) in high)
        {
            finding.NeedsReview = !supported.Contains(id);
        }
    }

    /// <summary>
    /// The same check for the findings that say a clause has no effect or passes a legal limit.
    /// Only the fact is in question here; which rule follows from it is not for the model to say.
    /// </summary>
    public static async Task ReviewLegalAsync(
        ModelClient model, LegalReview legal, IReadOnlyList<FactDefinition> definitions, IReadOnlyList<Clause> clauses, CancellationToken ct)
    {
        var byId = clauses.ToDictionary(c => c.Id);
        var meanings = definitions.ToDictionary(d => d.Code, d => d.Meaning);
        var strong = legal.Findings
            .Where(f => f.Effect is LegalEffect.Void or LegalEffect.LegalLimit && f.ClauseId != "" && !f.NeedsReview)
            .Select((finding, i) => (Id: $"L{i + 1}", Finding: finding))
            .ToList();
        if (strong.Count == 0) return;

        var answer = await model.AskAsync<Answer>(
            """
            You are a skeptical lawyer. Each claim says that a clause states a certain fact. Look for reasons why it does not: an exception in the clause, or wording that says something else.
            A meaning that starts with "Any" also covers ordinary wording. Who is harmed does not matter.
            supported: true only if the clause clearly states the fact. Return every id once.
            """,
            new
            {
                claims = strong.Select(s => new
                {
                    s.Id,
                    fact = meanings[s.Finding.FactCode],
                    quote = s.Finding.Quote,
                    clause = byId[s.Finding.ClauseId].Text
                })
            }, Schema, ct);

        var supported = answer.Reviews.Where(r => r.Supported).Select(r => r.Id).ToHashSet();
        foreach (var (id, finding) in strong)
        {
            finding.NeedsReview = !supported.Contains(id);
        }
    }

    private class Answer
    {
        public List<Review> Reviews { get; set; } = new();
    }

    private class Review
    {
        public string Id { get; set; } = string.Empty;
        public bool Supported { get; set; }
    }
}
