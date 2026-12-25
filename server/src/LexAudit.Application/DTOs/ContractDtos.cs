using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using LexAudit.Application.Audit.Law;
using LexAudit.Domain.Entities;
using LexAudit.Domain.ValueObjects;

namespace LexAudit.Application.DTOs;

public class ContractSummaryDto
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    /// <summary>Null until an audit completes.</summary>
    public string? RiskLevel { get; set; }
    public int? OverallRiskScore { get; set; }
}

public class ContractDetailDto
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public DateTime UploadedAt { get; set; }
    public string UserPartyRole { get; set; } = string.Empty;
    public string GoverningLaw { get; set; } = string.Empty;
    public string PartyRelation { get; set; } = string.Empty;
    public DateOnly? SignedOn { get; set; }
    public AuditReportDto? Report { get; set; }
}

public class AuditReportDto
{
    public Guid Id { get; set; }
    public string Language { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string ContractType { get; set; } = string.Empty;
    public string PlaybookVersion { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int TotalClauses { get; set; }
    public int AnalyzedClauses { get; set; }
    public int FlaggedFindings { get; set; }
    public int OverallRiskScore { get; set; }
    public string RiskClassification { get; set; } = string.Empty;
    public string ExecutiveSummary { get; set; } = string.Empty;
    public List<AuditFindingDto> Findings { get; set; } = new();
    /// <summary>Null when the contract is not under a law that the system covers.</summary>
    public LegalReview? LegalReview { get; set; }

    public static AuditReportDto From(AuditReport report) => new()
    {
        Id = report.Id,
        Language = report.Language,
        Status = report.Status.ToString(),
        ErrorMessage = report.ErrorMessage,
        ContractType = report.InferredContractType,
        LegalReview = LegalReview.FromJson(report.LegalReviewJson),
        PlaybookVersion = report.PlaybookVersion,
        Model = report.Model,
        TotalClauses = report.TotalClauses,
        AnalyzedClauses = report.AnalyzedClauses,
        FlaggedFindings = report.FlaggedFindings,
        OverallRiskScore = report.OverallRiskScore,
        RiskClassification = report.RiskClassification.ToString(),
        ExecutiveSummary = report.ExecutiveSummary,
        Findings = report.Findings
            .OrderByDescending(f => f.RiskLevel)
            .ThenBy(f => f.NeedsReview)
            .ThenBy(f => f.ClauseId, StringComparer.Ordinal)
            .Select(AuditFindingDto.From)
            .ToList()
    };
}

public class AuditFindingDto
{
    public Guid Id { get; set; }
    public string ClauseId { get; set; } = string.Empty;
    public string RuleCode { get; set; } = string.Empty;
    public bool NeedsReview { get; set; }
    public string VerbatimQuote { get; set; } = string.Empty;
    public string RiskTitle { get; set; } = string.Empty;
    public string RiskLevel { get; set; } = string.Empty;
    public string ReasoningText { get; set; } = string.Empty;
    public string WorstCaseScenario { get; set; } = string.Empty;
    public List<RedlineAlternative> Alternatives { get; set; } = new();

    public static AuditFindingDto From(AuditFinding finding) => new()
    {
        Id = finding.Id,
        ClauseId = finding.ClauseId,
        RuleCode = finding.RuleCode,
        NeedsReview = finding.NeedsReview,
        VerbatimQuote = finding.VerbatimQuote,
        RiskTitle = finding.RiskTitle,
        RiskLevel = finding.RiskLevel.ToString(),
        ReasoningText = finding.ReasoningText,
        WorstCaseScenario = finding.WorstCaseScenario,
        Alternatives = JsonSerializer.Deserialize<List<RedlineAlternative>>(finding.AlternativesJson) ?? new()
    };
}
