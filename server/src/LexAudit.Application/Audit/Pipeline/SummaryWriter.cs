using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Audit.Law;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>Writes the summary from the findings alone, so it cannot say more than the report can show.</summary>
public static class SummaryWriter
{
    private static readonly object Schema = JsonSchema.Object(("summary", JsonSchema.Text));

    public static async Task<string> WriteAsync(
        ModelClient model, ContractOverview overview, IReadOnlyList<AuditFinding> findings, LegalReview? legal, RiskLevel level, UserRole role, string language, CancellationToken ct)
    {
        var answer = await model.AskAsync<Answer>(
            $"""
            Write a summary of a contract audit in {AuditLanguage.PromptName(language)}, in plain words, for a business reader whose role in the contract is: {role}.
            Use two to four sentences: the overall risk level, the most serious problems, and what to negotiate first. Use only the findings given. If there are none, say that the checks found no significant risk for this role.
            legalNotes are points of law that a lawyer still has to confirm. If there are any, add one sentence on the most important one as a point to check with a lawyer. Do not call a clause void or illegal, and do not name an article of law.
            """,
            new
            {
                overview.ContractType,
                overallLevel = level.ToString(),
                findings = findings.Select(f => new
                {
                    level = f.RiskLevel.ToString(),
                    title = f.RiskTitle,
                    quote = f.VerbatimQuote,
                    worstCase = f.WorstCaseScenario,
                    confirmed = !f.NeedsReview
                }),
                legalNotes = legal?.Findings.Select(f => new { f.Title, effect = f.Effect.ToString() }) ?? []
            }, Schema, ct);
        return answer.Summary;
    }

    private class Answer
    {
        public string Summary { get; set; } = string.Empty;
    }
}
