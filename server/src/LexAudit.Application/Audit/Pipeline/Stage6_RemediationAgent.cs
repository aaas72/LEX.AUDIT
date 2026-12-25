using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Domain.ValueObjects;
using Microsoft.Extensions.Options;
using LexAudit.Application.Interfaces;
using LexAudit.Application.Configuration;

namespace LexAudit.Application.Audit.Pipeline;

public class Stage6_RemediationAgent
{
    private readonly IGeminiProvider _geminiProvider;
    private readonly AuditPromptsOptions _prompts;

    public Stage6_RemediationAgent(IGeminiProvider geminiProvider, IOptions<AuditPromptsOptions> options)
    {
        _geminiProvider = geminiProvider;
        _prompts = options.Value;
    }

    public async Task GenerateAlternativesAsync(List<AuditFinding> findings, UserRole role, string language, string apiKey, CancellationToken ct)
    {
        // Only run remediation on high-risk clauses
        var highRiskFindings = findings.Where(f => f.RiskLevel == RiskLevel.High || f.RiskLevel == RiskLevel.Critical).ToList();

        foreach (var finding in highRiskFindings)
        {
            ct.ThrowIfCancellationRequested();

            var prompt = PromptTemplate.Fill(_prompts.RemediationAgentPromptTemplate, role, finding.VerbatimQuote, AuditLanguage.PromptName(language));

            try 
            {
                var alternativesJson = await _geminiProvider.GenerateContentAsync(_prompts.RemediationAgentSystemInstruction, prompt, apiKey, ct);
                
                var alternatives = ModelJson.Parse<List<RedlineAlternative>>(alternativesJson) ?? new List<RedlineAlternative>();
                finding.AlternativesJson = JsonSerializer.Serialize(alternatives);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                finding.AlternativesJson = "[]";
            }
        }
    }
}
