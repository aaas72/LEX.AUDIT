using System;
using System.Collections.Generic;
using System.Linq;
using LexAudit.Application.Audit.Pipeline;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Law;

/// <summary>
/// Applies the law to checked facts. No model is involved. A rule counts whoever the clause favors,
/// because a clause without legal effect cannot be relied on by the user either.
/// </summary>
public class LegalAuditor(LawLibrary library)
{
    public LegalReview Audit(
        IReadOnlyList<Clause> clauses, ClauseReading reading, ContractOverview overview, UserRole role, PartyRelation relation, string language,
        DateOnly? signedOn = null)
    {
        var rules = library.Rules.Where(r => r.AppliesTo(overview.ContractType, relation)).ToList();
        var byId = clauses.ToDictionary(c => c.Id);
        var hits = new List<(LegalRule Rule, ClauseFact Fact, bool NeedsReview)>();

        foreach (var fact in reading.Facts.Select(f => EvidenceChecker.Check(f, byId[f.ClauseId])))
        {
            var candidates = rules.Where(r => r.Facts.Contains(fact.Code) && IsAgainstConsumer(r, fact, role) != false).ToList();
            // A number that failed the check may still have been over the limit, so that rule stays for review
            var rule = candidates.FirstOrDefault(r => r.WithinLimits(fact))
                ?? (fact.NeedsReview && fact.Value == null ? candidates.FirstOrDefault(r => r.HasLimit) : null);
            if (rule == null) continue;

            hits.Add((rule, fact, fact.NeedsReview || IsAgainstConsumer(rule, fact, role) == null));
        }

        var replaced = hits.SelectMany(h => h.Rule.Replaces.Select(code => (h.Fact.ClauseId, code))).ToHashSet();
        var findings = hits
            .Where(h => !replaced.Contains((h.Fact.ClauseId, h.Fact.Code)))
            .GroupBy(h => (h.Fact.ClauseId, h.Rule.Code))
            .Select(g => g.OrderBy(h => h.NeedsReview).First())
            .Select(h => Finding(h.Rule, language, signedOn, h.Fact, h.NeedsReview))
            .Concat(rules.Where(r => AppliesToTheWhole(r, clauses, reading, overview)).Select(r => Finding(r, language, signedOn)))
            .OrderBy(f => f.Effect)
            .ThenBy(f => f.NeedsReview)
            .ToList();

        var field = library.FieldOf(overview.ContractType);
        return new LegalReview
        {
            Country = library.Country,
            LibraryVersion = library.Version,
            CheckedOn = library.CheckedOn,
            SignedOn = signedOn,
            Field = field?.Name[language],
            Coverage = field?.Coverage,
            Findings = findings
        };
    }

    /// <returns>Null when the user's role does not tell who the consumer is.</returns>
    private static bool? IsAgainstConsumer(LegalRule rule, ClauseFact fact, UserRole role)
    {
        if (!rule.AgainstConsumer) return true;
        if (fact.Harms == Harm.Both) return false;
        return role switch
        {
            UserRole.Client => fact.Harms == Harm.User,
            UserRole.ServiceProvider => fact.Harms == Harm.Other,
            _ => null
        };
    }

    private static bool AppliesToTheWhole(
        LegalRule rule, IReadOnlyList<Clause> clauses, ClauseReading reading, ContractOverview overview)
    {
        if (rule.Always)
        {
            return rule.LanguageNot == null || (overview.ContractLanguage != "" && overview.ContractLanguage != rule.LanguageNot);
        }

        // Only a complete reading can show that a subject is missing
        return rule.MissingTopic != null
            && reading.Topics.Count == clauses.Count
            && !reading.Topics.Values.Contains(rule.MissingTopic.Value);
    }

    private LegalFinding Finding(LegalRule rule, string language, DateOnly? signedOn, ClauseFact? fact = null, bool needsReview = false) => new()
    {
        Code = rule.Code,
        Effect = rule.Effect,
        ClauseId = fact?.ClauseId ?? string.Empty,
        FactCode = fact?.Code ?? string.Empty,
        Quote = fact?.Quote ?? string.Empty,
        Title = rule.Title[language],
        Reason = rule.Reason[language],
        Condition = rule.Condition?[language] ?? string.Empty,
        NeedsReview = needsReview,
        Approved = rule.ApprovedBy != null,
        Citations = rule.Articles.Select(key =>
        {
            var article = library.Articles[key];
            var source = library.Sources[article.Source];
            return new LegalCitation(source.Name[language], source.Number, article.Article, article.Text, source.Url, article.Since, signedOn < article.Since);
        }).ToList()
    };
}
