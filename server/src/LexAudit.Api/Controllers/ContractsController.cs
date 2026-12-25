using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Threading.Tasks;
using System.Threading;
using System.IO;
using System;
using System.Linq;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using LexAudit.Application.Audit;
using LexAudit.Domain.Entities;
using LexAudit.Domain.Enums;
using LexAudit.Application.DTOs;
using LexAudit.Infrastructure.Persistence;

namespace LexAudit.Api.Controllers;

[ApiController]
[Route("api/v1/contracts")]
[Authorize]
public class ContractsController : ControllerBase
{
    private readonly AuditOrchestrator _orchestrator;
    private readonly AppDbContext _dbContext;

    public ContractsController(AuditOrchestrator orchestrator, AppDbContext dbContext)
    {
        _orchestrator = orchestrator;
        _dbContext = dbContext;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(25_000_000)] // 25 MB max
    public async Task<IActionResult> UploadContract(
        IFormFile file, 
        [FromForm] UserRole userRole,
        [FromForm] GoverningLaw governingLaw,
        [FromForm] PartyRelation partyRelation,
        [FromForm] DateOnly? signedOn,
        CancellationToken ct)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_NO_FILE" });
        }

        if (!Enum.IsDefined(userRole))
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_ROLE" });
        }

        if (governingLaw == GoverningLaw.Unknown || !Enum.IsDefined(governingLaw))
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_LAW" });
        }

        if (userRole is UserRole.Employer or UserRole.Employee)
        {
            partyRelation = PartyRelation.Employment;
        }
        else if (governingLaw != GoverningLaw.Turkey)
        {
            partyRelation = PartyRelation.Unknown; // Only a legal review needs it
        }
        else if (partyRelation is not (PartyRelation.Business or PartyRelation.Consumer or PartyRelation.Private))
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_RELATION" });
        }

        // One day of slack, because the user can be in a time zone ahead of UTC
        if (signedOn > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_DATE" });
        }

        if (file.ContentType != "application/pdf")
        {
            return BadRequest(new { error = "AUDIT.UPLOAD.ERROR_PDF_ONLY_API" });
        }

        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out var userId))
        {
            return Unauthorized("User not identified.");
        }

        var dbUser = await _dbContext.Users.FindAsync(new object[] { userId }, ct);
        if (dbUser == null)
        {
            return Unauthorized("User not found in DB.");
        }

        if (string.IsNullOrWhiteSpace(dbUser.GeminiApiKey))
        {
            return BadRequest(new { error = "Gemini API Key is missing. Please set your API key in Settings before auditing." });
        }

        // Create Contract Entity
        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            User = dbUser,
            FileName = file.FileName,
            UserPartyRole = userRole,
            GoverningLaw = governingLaw,
            PartyRelation = partyRelation,
            SignedOn = signedOn,
            PageCount = 0 
        };

        // Add to DB immediately so it's tracked
        _dbContext.Contracts.Add(contract);
        await _dbContext.SaveChangesAsync(ct);

        // Get language from header (ar, en, tr)
        var language = AuditLanguage.Normalize(Request.Headers.AcceptLanguage.ToString());

        // Run Audit Pipeline
        using var stream = file.OpenReadStream();
        var report = await _orchestrator.RunAuditAsync(contract, stream, language, ct);

        // Record the outcome even if the client has disconnected, failed audits included
        _dbContext.AuditReports.Add(report);
        await _dbContext.SaveChangesAsync(CancellationToken.None);

        if (report.Status == AuditStatus.Failed)
        {
            return BadRequest(new { error = report.ErrorMessage });
        }

        return Ok(new { 
            contractId = contract.Id,
            auditReportId = report.Id 
        });
    }

    [HttpGet]
    public async Task<IActionResult> GetMyContracts(CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out var userId))
        {
            return Unauthorized();
        }

        var contracts = await _dbContext.Contracts
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.UploadedAt)
            .Select(c => new ContractSummaryDto
            {
                Id = c.Id,
                FileName = c.FileName,
                UploadedAt = c.UploadedAt,
                // Contracts audited before reports were stored have none
                Status = c.AuditReport == null ? "NoReport" : c.AuditReport.Status.ToString(),
                RiskLevel = c.AuditReport != null && c.AuditReport.Status == AuditStatus.Completed
                    ? c.AuditReport.RiskClassification.ToString()
                    : null,
                OverallRiskScore = c.AuditReport != null && c.AuditReport.Status == AuditStatus.Completed
                    ? c.AuditReport.OverallRiskScore
                    : null
            })
            .ToListAsync(ct);

        return Ok(contracts);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetContractDetails(Guid id, CancellationToken ct)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userIdStr) || !Guid.TryParse(userIdStr, out var userId))
        {
            return Unauthorized();
        }

        var contract = await _dbContext.Contracts
            .AsNoTracking()
            .Include(c => c.AuditReport!)
            .ThenInclude(r => r.Findings)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);

        if (contract == null)
        {
            return NotFound();
        }

        var dto = new ContractDetailDto
        {
            Id = contract.Id,
            FileName = contract.FileName,
            UploadedAt = contract.UploadedAt,
            UserPartyRole = contract.UserPartyRole.ToString(),
            GoverningLaw = contract.GoverningLaw.ToString(),
            PartyRelation = contract.PartyRelation.ToString(),
            SignedOn = contract.SignedOn,
            Report = contract.AuditReport == null ? null : AuditReportDto.From(contract.AuditReport)
        };

        return Ok(dto);
    }
}
