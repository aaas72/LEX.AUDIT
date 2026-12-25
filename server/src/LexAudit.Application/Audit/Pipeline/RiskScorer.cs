using System;
using System.Collections.Generic;
using System.Linq;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

/// <summary>
/// The worst finding sets the band of the score and further findings move it up inside that band,
/// so many small issues never outrank a critical one and a critical one never averages out.
/// </summary>
public static class RiskScorer
{
    public static (int Score, RiskLevel Level) Score(IEnumerable<AuditFinding> findings)
    {
        // An unconfirmed finding counts one level lower until a lawyer reviews it
        var levels = findings
            .Select(f => f.NeedsReview && f.RiskLevel > RiskLevel.Low ? f.RiskLevel - 1 : f.RiskLevel)
            .Where(level => level > RiskLevel.Low)
            .ToList();
        if (levels.Count == 0) return (0, RiskLevel.Low);

        var worst = levels.Max();
        var (floor, ceiling) = worst switch
        {
            RiskLevel.Critical => (76, 100),
            RiskLevel.High => (51, 75),
            _ => (26, 50)
        };
        var others = levels.Sum(Weight) - Weight(worst);
        return (Math.Min(ceiling, floor + others), worst);
    }

    private static int Weight(RiskLevel level) => level switch
    {
        RiskLevel.Critical => 8,
        RiskLevel.High => 5,
        _ => 2
    };
}
