using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

public record Conflict(string FirstClauseId, string FirstQuote, string SecondClauseId, string SecondQuote, string Explanation);

public class ContractOverview
{
    public bool IsContract { get; set; }
    public string RejectionReason { get; set; } = string.Empty;
    public string ContractType { get; set; } = "Other";

    /// <summary>ar, en, tr or other. Empty when unknown.</summary>
    public string ContractLanguage { get; set; } = string.Empty;
    public List<Conflict> Conflicts { get; set; } = new();
}

/// <summary>Reads the contract as a whole: what it is, and where its clauses contradict each other.</summary>
public static class ContractReader
{
    private static readonly string[] ContractTypes =
    [
        "Services", "Supply", "Sale", "Software", "Construction", "Distribution", "Employment", "Lease", "RealEstateSale",
        "Confidentiality", "Loan", "Partnership", "Investment", "Energy", "Education", "Other"
    ];

    private static readonly string[] Languages = ["ar", "en", "tr", "other"];

    private static readonly object Schema = JsonSchema.Object(
        ("isContract", JsonSchema.Flag),
        ("rejectionReason", JsonSchema.Text),
        ("contractType", JsonSchema.OneOf(ContractTypes)),
        ("contractLanguage", JsonSchema.OneOf(Languages)),
        ("conflicts", JsonSchema.List(JsonSchema.Object(
            ("firstClauseId", JsonSchema.Text),
            ("firstQuote", JsonSchema.Text),
            ("secondClauseId", JsonSchema.Text),
            ("secondQuote", JsonSchema.Text),
            ("explanation", JsonSchema.Text)))));

    public static Task<ContractOverview> ReadAsync(
        ModelClient model, IReadOnlyList<Clause> clauses, UserRole role, string language, CancellationToken ct)
    {
        var name = AuditLanguage.PromptName(language);
        return model.AskAsync<ContractOverview>(
            $"""
            You read contracts in Arabic, Turkish and English.
            1. isContract: true for a contract, agreement, terms of service, privacy policy or NDA, also when it is badly drafted. Otherwise false, and give the reason in {name} in rejectionReason. Leave rejectionReason empty for contracts.
            2. contractType: the closest type. Supply is repeated delivery and Sale a single one. Construction is any work with a result to deliver, such as a building or repair. Distribution includes agency, dealership and franchise. Education is a student's contract with a school or course; a teacher's contract is Employment.
            3. contractLanguage: the language of the contract. For a contract in two languages, "tr" if one of them is Turkish.
            4. conflicts: pairs of clauses that cannot both be applied, such as two different payment periods for the same invoice. A general rule with a stated exception is not a conflict. Copy each quote exactly from its clause. Write the explanation in {name}, in one sentence, for a reader whose role is {role}. Return an empty list if there are none.
            """,
            new { clauses = clauses.Select(c => new { c.Id, c.Text }) }, Schema, ct);
    }
}
