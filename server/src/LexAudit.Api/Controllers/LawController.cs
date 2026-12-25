using LexAudit.Application.Audit;
using LexAudit.Application.Audit.Law;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LexAudit.Api.Controllers;

[ApiController]
[Route("api/v1/law")]
[Authorize]
public class LawController : ControllerBase
{
    private const int MaxQueryLength = 200;

    [HttpGet("search")]
    public IActionResult Search([FromQuery] string? q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length > MaxQueryLength) return BadRequest(new { error = "LAW_PAGE.ERROR_QUERY" });

        return Ok(LawTexts.Turkey.Search(q, AuditLanguage.Normalize(Request.Headers.AcceptLanguage.ToString())));
    }
}
