using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class EvidenceController : ControllerBase
{
    private readonly IEvidenceService _evidenceService;
    private readonly ILogger<EvidenceController> _logger;

    public EvidenceController(
        IEvidenceService evidenceService,
        ILogger<EvidenceController> logger)
    {
        _evidenceService = evidenceService;
        _logger = logger;
    }

    // POST: api/evidence
    [HttpPost]
    public async Task<ActionResult<EvidenceSearchResponse>> SearchEvidence([FromBody] EvidenceSearchRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Query))
        {
            return BadRequest(new { success = false, message = "Vui lòng nhập thông tin cần xác thực." });
        }

        if (string.IsNullOrWhiteSpace(request.ApiKey))
        {
            return BadRequest(new { success = false, message = "Gemini API Key không được để trống." });
        }

        try
        {
            var evidence = await _evidenceService.FindEvidenceAsync(new EvidenceRequest
            {
                Query = request.Query.Trim(),
                ApiKey = request.ApiKey.Trim(),
                MaxResults = request.MaxResults
            });

            return Ok(new EvidenceSearchResponse
            {
                Success = true,
                Evidence = evidence.Select(e => new EvidenceItemDto
                {
                    Title = e.Title,
                    Url = e.Url,
                    Snippet = e.Snippet,
                    Location = e.Location,
                    Reasoning = e.Reasoning,
                    Confidence = e.Confidence,
                    SourceLabel = e.SourceLabel,
                    SourceScore = e.SourceScore
                }).ToList()
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in evidence search");
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }
}
