using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using LexAudit.Application.Audit.Rules;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Law;

/// <summary>
/// The law of one country as rules that each rest on the exact text of an article.
/// Only articles in this library are ever cited, so the model cannot invent a law.
/// </summary>
public sealed class LawLibrary
{
    private static readonly Lazy<LawLibrary> ShippedTurkey = new(() => Load("LexAudit.turkey.json"));

    public static LawLibrary Turkey => ShippedTurkey.Value;

    /// <summary>The library of a country, or null when there is none yet.</summary>
    public static LawLibrary? For(GoverningLaw law) => law == GoverningLaw.Turkey ? Turkey : null;

    public required string Country { get; init; }
    public required string Version { get; init; }

    /// <summary>The day on which the articles were compared with the official publication.</summary>
    public required string CheckedOn { get; init; }

    public required Dictionary<string, LawSource> Sources { get; init; }
    public required Dictionary<string, LawArticle> Articles { get; init; }
    public required List<LegalField> Fields { get; init; }

    /// <summary>Facts that only matter to the law. Rules can also use the facts of the playbook.</summary>
    public required List<FactDefinition> Facts { get; init; }

    /// <summary>In order: for one fact in a clause, the first rule that fits decides.</summary>
    public required List<LegalRule> Rules { get; init; }

    public LegalField? FieldOf(string contractType) => Fields.FirstOrDefault(f => f.ContractTypes.Contains(contractType));

    /// <summary>The facts that can make a difference for this contract, so the model is not asked about the rest.</summary>
    public IEnumerable<FactDefinition> FactsFor(string contractType, PartyRelation relation)
    {
        var used = Rules.Where(r => r.AppliesTo(contractType, relation)).SelectMany(r => r.Facts).ToHashSet();
        return Facts.Where(f => used.Contains(f.Code));
    }

    private static LawLibrary Load(string name)
    {
        using var stream = typeof(LawLibrary).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is not embedded in the application.");
        return JsonSerializer.Deserialize<LawLibrary>(stream, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        })!;
    }
}

public sealed class LawSource
{
    public required string Number { get; init; }
    public required Dictionary<string, string> Name { get; init; }
    public required string Url { get; init; }
}

public sealed class LawArticle
{
    /// <summary>A key of <see cref="LawLibrary.Sources"/>.</summary>
    public required string Source { get; init; }
    public required string Article { get; init; }

    /// <summary>Passages copied word for word from the official text.</summary>
    public required List<string> Text { get; init; }

    /// <summary>The day from which this wording applies. A contract signed earlier may fall under an older text.
    /// Null when it also reaches contracts signed before it, such as a cap on rent renewals or a step required before court.</summary>
    public required DateOnly? Since { get; init; }
}

public sealed class LegalField
{
    public required string Code { get; init; }
    public required List<string> ContractTypes { get; init; }
    public required Coverage Coverage { get; init; }
    public required Dictionary<string, string> Name { get; init; }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum Coverage
{
    /// <summary>The main rules of the field are in the library.</summary>
    Core,
    /// <summary>Only a few rules of the field are in the library.</summary>
    Initial
}

/// <summary>What the law does with a clause. This is separate from how harmful the clause is commercially.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LegalEffect
{
    /// <summary>The law gives the clause no effect.</summary>
    Void,
    /// <summary>The law allows the clause only up to a limit.</summary>
    LegalLimit,
    /// <summary>The clause or contract needs a certain form.</summary>
    FormRequired,
    /// <summary>A judge can reduce or adapt the clause.</summary>
    Adjustable,
    /// <summary>The clause is likely to be enforced as written.</summary>
    Enforceable,
    /// <summary>The contract is silent and the law supplies the rule.</summary>
    LawFillsGap,
    /// <summary>The answer depends on a point that a lawyer must settle.</summary>
    LawyerQuestion
}

/// <summary>A rule without facts applies to the contract itself: always, or when a topic is missing.</summary>
public sealed class LegalRule
{
    public required string Code { get; init; }
    public required LegalEffect Effect { get; init; }
    public List<string> Facts { get; init; } = new();

    /// <summary>Null means every type of contract.</summary>
    public List<string>? ContractTypes { get; init; }
    public List<string> ExceptTypes { get; init; } = new();

    /// <summary>Null means every relation.</summary>
    public List<PartyRelation>? Relations { get; init; }

    /// <summary>The rule fits only a number over this limit.</summary>
    public Limit? Above { get; init; }

    /// <summary>The rule fits only a number under this limit.</summary>
    public Limit? Below { get; init; }

    /// <summary>The rule fits only a clause that works against the consumer.</summary>
    public bool AgainstConsumer { get; init; }

    public bool Always { get; init; }

    /// <summary>With <see cref="Always"/>: only when the contract is in another language than this.</summary>
    public string? LanguageNot { get; init; }
    public ClauseCategory? MissingTopic { get; init; }

    /// <summary>Facts that say the same as this rule in more general terms, to leave out when it fits.</summary>
    public List<string> Replaces { get; init; } = new();

    public required List<string> Articles { get; init; }
    public required Dictionary<string, string> Title { get; init; }
    public required Dictionary<string, string> Reason { get; init; }

    /// <summary>What the user must find out before relying on the rule.</summary>
    public Dictionary<string, string>? Condition { get; init; }

    /// <summary>The licensed lawyer who approved the rule. Null until one has.</summary>
    public string? ApprovedBy { get; init; }

    public bool AppliesTo(string contractType, PartyRelation relation) =>
        (ContractTypes == null || ContractTypes.Contains(contractType))
        && !ExceptTypes.Contains(contractType)
        && (Relations == null || Relations.Contains(relation));

    public bool HasLimit => Above != null || Below != null;

    public bool WithinLimits(ClauseFact fact) =>
        (Above == null || fact.Unlimited || Above.Excess(fact) > 0)
        && (Below == null || (!fact.Unlimited && Below.Excess(fact) < 0));
}

public sealed class Limit
{
    public required double Value { get; init; }
    public required string Unit { get; init; }

    /// <summary>
    /// How far the number is over the limit, below zero when under it, or null when the two cannot be compared.
    /// Months have no fixed length, so periods less than a day apart count as equal.
    /// </summary>
    public double? Excess(ClauseFact fact)
    {
        var days = ClauseFact.ToDays(Value, Unit);
        var excess = days == null ? fact.In(Unit) - Value : fact.In("days") - days;
        return days != null && excess is > -1 and < 1 ? 0 : excess;
    }
}
