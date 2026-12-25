using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;

namespace LexAudit.Application.Audit.Pipeline;

public class Stage4_RiskTaxonomyAuditor
{
    public async Task AuditRisksAsync(List<AuditFinding> findings, UserRole userRole, CancellationToken ct, string language = "en")
    {
        // Deterministic Risk Assessment based on role.
        // Example: High Liability Cap is GOOD for ServiceProvider but BAD for Client.
        foreach (var finding in findings)
        {
            ct.ThrowIfCancellationRequested();

            if (finding.Category == ClauseCategory.LiabilityCap)
            {
                if (userRole == UserRole.Client)
                {
                    finding.RiskLevel = RiskLevel.High;
                    (finding.RiskTitle, finding.ReasoningText) = ClientLiabilityText(language);
                    finding.ImpactScore = 8;
                }
                else
                {
                    finding.RiskLevel = RiskLevel.Low;
                    finding.RiskTitle = "Standard Liability Cap";
                    finding.ReasoningText = "The liability cap protects your business from catastrophic claims.";
                    finding.ImpactScore = 2;
                }
            }
            
            await Task.Yield();
        }
    }

    private static (string Title, string Reasoning) ClientLiabilityText(string language) => language switch
    {
        "ar" => ("بند مسؤولية يحتاج إلى مراجعة",
            "يتناول هذا البند المسؤولية. إن كان يحدّ مما يمكنك المطالبة به من مقدم الخدمة، فقد تتحمل بنفسك خسائر إخلاله بالعقد."),
        "tr" => ("İncelenmesi gereken sorumluluk maddesi",
            "Bu madde sorumluluğu düzenliyor. Hizmet sağlayıcıdan talep edebileceğiniz tutarı sınırlıyorsa, sözleşme ihlalinden doğan zararı siz üstlenebilirsiniz."),
        _ => ("Liability clause to review",
            "This clause deals with liability. If it limits what you can claim from the service provider, you may bear the losses from its breach yourself.")
    };
}
