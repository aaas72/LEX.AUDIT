using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Domain.ValueObjects;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>Writes the worst case and the alternative wording for the findings that rest on a clause.</summary>
public class AdviceWriter(Playbook playbook)
{
    private const int FindingsPerRequest = 8;

    private static readonly object Schema = JsonSchema.Object(
        ("advice", JsonSchema.List(JsonSchema.Object(
            ("id", JsonSchema.Text),
            ("worstCase", JsonSchema.Text),
            ("alternatives", JsonSchema.List(JsonSchema.Object(
                ("level", JsonSchema.OneOf(["AGGRESSIVE", "BALANCED", "MINIMAL"])),
                ("label", JsonSchema.Text),
                ("redlinedText", JsonSchema.Text),
                ("justification", JsonSchema.Text))))))));

    public async Task WriteAsync(
        ModelClient model, IReadOnlyList<AuditFinding> findings, IReadOnlyList<Clause> clauses, UserRole role, string language, CancellationToken ct)
    {
        var byId = clauses.ToDictionary(c => c.Id);
        var name = AuditLanguage.PromptName(language);
        var instructions =
            $"""
            You are an expert contract negotiator for the user, whose role in the contract is: {role}.
            For every finding id, return once:
            - worstCase: what could happen to the user if the clause is signed as it is, in {name}, in one or two plain sentences. Use only what the clause says. Do not cite laws.
            - alternatives: for a finding of level High or Critical, three rewrites of the clause that reduce the risk: AGGRESSIVE (best for the user), BALANCED (fair to both) and MINIMAL (smallest change). For other levels, an empty list.
              Write redlinedText in the language of the clause, and label and justification in {name}. Do not invent names, amounts or dates; use brackets such as [amount] where the parties must decide.
            """;

        foreach (var batch in findings.Where(f => byId.ContainsKey(f.ClauseId) && playbook.Find(f.RuleCode) != null).Chunk(FindingsPerRequest))
        {
            var ids = batch.Select((finding, i) => (Id: $"F{i + 1}", Finding: finding)).ToList();
            var answer = await model.AskAsync<Answer>(instructions, new
            {
                findings = ids.Select(f => new
                {
                    f.Id,
                    level = f.Finding.RiskLevel.ToString(),
                    problem = playbook.Find(f.Finding.RuleCode)!.Meaning,
                    quote = f.Finding.VerbatimQuote,
                    clause = byId[f.Finding.ClauseId].Text
                })
            }, Schema, ct);

            foreach (var (id, finding) in ids)
            {
                var advice = answer.Advice.FirstOrDefault(a => a.Id == id);
                if (advice == null) continue;
                finding.WorstCaseScenario = advice.WorstCase;
                finding.AlternativesJson = JsonSerializer.Serialize(
                    finding.RiskLevel >= RiskLevel.High ? advice.Alternatives : new List<RedlineAlternative>());
            }
        }
    }

    private class Answer
    {
        public List<FindingAdvice> Advice { get; set; } = new();
    }

    private class FindingAdvice
    {
        public string Id { get; set; } = string.Empty;
        public string WorstCase { get; set; } = string.Empty;
        public List<RedlineAlternative> Alternatives { get; set; } = new();
    }
}
