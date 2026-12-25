using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Rules;

/// <summary>
/// The negotiation policy. The model reports what a clause says; these rules alone decide how risky that is,
/// so the same facts always give the same level.
/// </summary>
public sealed class Playbook
{
    private static readonly Lazy<Playbook> Shipped = new(Load);

    public static Playbook Default => Shipped.Value;

    public required string Version { get; init; }
    public required List<Rule> Rules { get; init; }
    public required List<ExpectedTopic> ExpectedTopics { get; init; }

    public IEnumerable<FactDefinition> Facts => Rules.Select(r => new FactDefinition(r.Code, r.Meaning));

    public Rule? Find(string code) => Rules.FirstOrDefault(r => r.Code == code);

    private static Playbook Load()
    {
        using var stream = typeof(Playbook).Assembly.GetManifestResourceStream("LexAudit.playbook.json")
            ?? throw new InvalidOperationException("The playbook is not embedded in the application.");
        return JsonSerializer.Deserialize<Playbook>(stream, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        })!;
    }
}

public sealed class Rule
{
    public required string Code { get; init; }

    /// <summary>Tells the model when to report this fact.</summary>
    public required string Meaning { get; init; }

    public required RiskLevel Level { get; init; }

    /// <summary>The level when the clause binds both parties equally. Null means it is not a risk then.</summary>
    public RiskLevel? MutualLevel { get; init; }

    /// <summary>The level when there is no cap, end date or other limit.</summary>
    public RiskLevel? UnlimitedLevel { get; init; }

    public List<Step> Steps { get; init; } = new();
    public required Dictionary<string, string> Title { get; init; }
    public required Dictionary<string, string> Reason { get; init; }

    public RiskLevel? Judge(ClauseFact fact)
    {
        if (fact.Harms == Harm.Other) return null;

        var level = Level;
        foreach (var step in Steps.Where(s => s.Matches(fact)))
        {
            if (step.Level > level) level = step.Level;
        }

        if (fact.Unlimited && UnlimitedLevel > level) level = UnlimitedLevel.Value;
        if (fact.Harms == Harm.Both) return MutualLevel == null ? null : (RiskLevel)Math.Min((int)level, (int)MutualLevel);
        return level;
    }
}

public sealed class Step
{
    /// <summary>"days" or "percent". Weeks, months and years in a contract are converted to days.</summary>
    public required string Unit { get; init; }

    /// <summary>"atLeast" or "atMost".</summary>
    public required string Compare { get; init; }

    public required double Value { get; init; }
    public required RiskLevel Level { get; init; }

    public bool Matches(ClauseFact fact)
    {
        var amount = fact.In(Unit);
        return amount != null && (Compare == "atLeast" ? amount >= Value : amount <= Value);
    }
}

/// <summary>A subject that this type of contract should cover. Its absence is a finding.</summary>
public sealed class ExpectedTopic
{
    public required ClauseCategory Topic { get; init; }
    public required List<string> ContractTypes { get; init; }
    public required List<UserRole> Roles { get; init; }
    public required RiskLevel Level { get; init; }
    public required Dictionary<string, string> Title { get; init; }
    public required Dictionary<string, string> Reason { get; init; }
}

public enum Harm
{
    User,
    Other,
    Both
}

/// <summary>One thing that a clause says, as reported by the model and checked against the contract text.</summary>
public sealed record ClauseFact(
    string ClauseId, string Code, Harm Harms, string Quote, double? Value, string? Unit, bool Unlimited, bool NeedsReview = false)
{
    /// <summary>The value in the given unit, or null when it is of another kind. Periods can be asked for in days.</summary>
    public double? In(string unit) => unit == Unit ? Value : unit == "days" ? ToDays(Value, Unit) : null;

    public static double? ToDays(double? value, string? unit) => unit switch
    {
        "days" => value,
        "weeks" => value * 7,
        "months" => value * 365 / 12,
        "years" => value * 365,
        _ => null
    };
}

/// <summary>A fact that the model looks for. The meaning tells it when to report the fact.</summary>
public sealed record FactDefinition(string Code, string Meaning);
