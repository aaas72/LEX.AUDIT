using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

/// <param name="Topics">The subject of every clause that the model read, by clause id.</param>
public record ClauseReading(IReadOnlyDictionary<string, ClauseCategory> Topics, IReadOnlyList<ClauseFact> Facts);

/// <summary>Has the model read every clause and report facts from a fixed list. It does not judge risk.</summary>
public class ClauseReader(IReadOnlyList<FactDefinition> definitions)
{
    private const int BatchCharacters = 12_000;
    private const int ParallelRequests = 4;
    private static readonly string[] Units = ["none", "hours", "days", "weeks", "months", "years", "percent", "money"];

    private readonly object _schema = JsonSchema.Object(
        ("clauses", JsonSchema.List(JsonSchema.Object(
            ("clauseId", JsonSchema.Text),
            ("topic", JsonSchema.OneOf(Enum.GetNames<ClauseCategory>())),
            ("facts", JsonSchema.List(JsonSchema.Object(
                ("code", JsonSchema.OneOf(definitions.Select(d => d.Code))),
                ("harms", JsonSchema.OneOf(["user", "other", "both"])),
                ("quote", JsonSchema.Text),
                ("value", JsonSchema.OptionalNumber),
                ("unit", JsonSchema.OneOf(Units)),
                ("unlimited", JsonSchema.Flag))))))));

    public async Task<ClauseReading> ReadAsync(
        ModelClient model, IReadOnlyList<Clause> clauses, UserRole role, string contractType, CancellationToken ct)
    {
        var topics = new Dictionary<string, ClauseCategory>();
        var facts = new List<ClauseFact>();

        // The model sometimes skips a clause in a long list, so skipped clauses get a second reading
        var unread = clauses;
        for (var round = 0; round < 2 && unread.Count > 0; round++)
        {
            using var gate = new SemaphoreSlim(ParallelRequests);
            var answers = await Task.WhenAll(Batches(unread).Select(async batch =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    return await model.AskAsync<Answer>(
                        Instructions(role, contractType), new { clauses = batch.Select(c => new { c.Id, c.Text }) }, _schema, ct);
                }
                finally
                {
                    gate.Release();
                }
            }));

            var known = unread.Select(c => c.Id).ToHashSet();
            foreach (var clause in answers.SelectMany(a => a.Clauses).Where(c => known.Contains(c.ClauseId)))
            {
                if (!topics.TryAdd(clause.ClauseId, Enum.TryParse<ClauseCategory>(clause.Topic, out var topic) ? topic : ClauseCategory.Unknown))
                {
                    continue;
                }

                facts.AddRange(clause.Facts
                    .Where(f => definitions.Any(d => d.Code == f.Code))
                    .Select(f => new ClauseFact(
                        clause.ClauseId, f.Code, Enum.TryParse<Harm>(f.Harms, true, out var harm) ? harm : Harm.User,
                        f.Quote, f.Value, f.Unit, f.Unlimited)));
            }

            unread = unread.Where(c => !topics.ContainsKey(c.Id)).ToList();
        }

        return new ClauseReading(topics, facts);
    }

    private string Instructions(UserRole role, string contractType) =>
        $"""
        You read clauses of a contract (type: {contractType}) in Arabic, Turkish or English. The user's role in it is: {role}.
        Return every clause id once, with its topic and the facts it states.

        Report a fact only when the clause itself says it, and report every fact that applies. Ordinary, balanced wording has no facts, except for a code whose meaning starts with "Any": report that one also for ordinary wording.
        Do not judge how serious a fact is.
        - harms: "user" if the fact works against the user, "other" if it works against the other side, "both" if it binds both sides equally.
        - quote: the shortest passage that proves the fact, copied character for character from the clause.
        - value and unit: only a number that the quote states, in the unit it states. Otherwise null and "none".
        - unlimited: true only if the clause says there is no cap, no end date or no other limit, or says so in effect ("in perpetuity").

        Fact codes:
        {string.Join("\n", definitions.Select(d => $"- {d.Code}: {d.Meaning}"))}
        """;

    private static IEnumerable<List<Clause>> Batches(IEnumerable<Clause> clauses)
    {
        var batch = new List<Clause>();
        var size = 0;
        foreach (var clause in clauses)
        {
            if (batch.Count > 0 && size + clause.Text.Length > BatchCharacters)
            {
                yield return batch;
                batch = new List<Clause>();
                size = 0;
            }

            batch.Add(clause);
            size += clause.Text.Length;
        }

        if (batch.Count > 0) yield return batch;
    }

    private class Answer
    {
        public List<ReadClause> Clauses { get; set; } = new();
    }

    private class ReadClause
    {
        public string ClauseId { get; set; } = string.Empty;
        public string Topic { get; set; } = string.Empty;
        public List<ReadFact> Facts { get; set; } = new();
    }

    private class ReadFact
    {
        public string Code { get; set; } = string.Empty;
        public string Harms { get; set; } = string.Empty;
        public string Quote { get; set; } = string.Empty;
        public double? Value { get; set; }
        public string? Unit { get; set; }
        public bool Unlimited { get; set; }
    }
}
