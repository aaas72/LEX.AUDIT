using System;
using System.Collections.Generic;
using System.Linq;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>Turns checked facts into findings with the rules of the playbook. No model is involved.</summary>
public class PlaybookAuditor(Playbook playbook)
{
    public const string MissingTopicCode = "MISSING_CLAUSE";
    public const string ConflictCode = "CONFLICTING_CLAUSES";

    public List<AuditFinding> Audit(
        IReadOnlyList<Clause> clauses, ClauseReading reading, ContractOverview overview, UserRole role, string language)
    {
        var byId = clauses.ToDictionary(c => c.Id);
        var findings = new List<AuditFinding>();

        foreach (var fact in reading.Facts.Where(f => playbook.Find(f.Code) != null).Select(f => EvidenceChecker.Check(f, byId[f.ClauseId])))
        {
            var rule = playbook.Find(fact.Code)!;
            var level = rule.Judge(fact);
            // A number that failed the check may have been the serious one, so the finding stays for review
            if (level == RiskLevel.Low && fact.NeedsReview) level = RiskLevel.Medium;
            if (level is null or RiskLevel.Low) continue;

            findings.Add(new AuditFinding
            {
                ClauseId = fact.ClauseId,
                RuleCode = rule.Code,
                Category = reading.Topics[fact.ClauseId],
                VerbatimQuote = fact.Quote,
                RiskLevel = level.Value,
                RiskTitle = rule.Title[language],
                ReasoningText = rule.Reason[language],
                NeedsReview = fact.NeedsReview
            });
        }

        // The same fact in one clause counts once, at its highest level
        findings = findings
            .GroupBy(f => (f.ClauseId, f.RuleCode))
            .Select(g => g.OrderByDescending(f => f.RiskLevel).ThenBy(f => f.NeedsReview).First())
            .ToList();

        findings.AddRange(Conflicts(overview, byId, language));

        // Only a complete reading can show that a subject is missing
        if (reading.Topics.Count == clauses.Count)
        {
            findings.AddRange(MissingTopics(reading, overview, role, language));
        }

        return findings;
    }

    private static IEnumerable<AuditFinding> Conflicts(
        ContractOverview overview, IReadOnlyDictionary<string, Clause> byId, string language)
    {
        foreach (var conflict in overview.Conflicts)
        {
            if (!byId.TryGetValue(conflict.FirstClauseId, out var first) || !byId.TryGetValue(conflict.SecondClauseId, out var second)) continue;
            var firstQuote = EvidenceChecker.FindQuote(first.Text, conflict.FirstQuote);
            var secondQuote = EvidenceChecker.FindQuote(second.Text, conflict.SecondQuote);
            // A conflict rests entirely on its two quotes, so without both there is nothing to show
            if (firstQuote == null || secondQuote == null || first.Id == second.Id) continue;

            yield return new AuditFinding
            {
                ClauseId = first.Id,
                RuleCode = ConflictCode,
                VerbatimQuote = $"{firstQuote}\n\n{secondQuote}",
                RiskLevel = RiskLevel.Medium,
                RiskTitle = language switch
                {
                    "ar" => "بندان متعارضان",
                    "tr" => "Çelişen iki madde",
                    _ => "Two clauses conflict"
                },
                ReasoningText = conflict.Explanation
            };
        }
    }

    private IEnumerable<AuditFinding> MissingTopics(ClauseReading reading, ContractOverview overview, UserRole role, string language)
    {
        var present = reading.Topics.Values.ToHashSet();
        return playbook.ExpectedTopics
            .Where(e => e.ContractTypes.Contains(overview.ContractType) && e.Roles.Contains(role))
            .Where(e => !present.Contains(e.Topic)
                // Contracts often name the governing law without a separate dispute clause
                && !(e.Topic == ClauseCategory.DisputeResolution && present.Contains(ClauseCategory.GoverningLaw)))
            .Select(e => new AuditFinding
            {
                RuleCode = MissingTopicCode,
                Category = e.Topic,
                RiskLevel = e.Level,
                RiskTitle = e.Title[language],
                ReasoningText = e.Reason[language]
            });
    }
}
