using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class PriceChangesController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public PriceChangesController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    private bool IsUserAdmin()
    {
        if (User.Identity?.IsAuthenticated != true) return false;
        var adminClaim = User.FindFirst("admin");
        return adminClaim != null && (adminClaim.Value == "true" || adminClaim.Value.ToLower() == "true");
    }

    // GET: api/price-changes/:productId
    [HttpGet("{productId}")]
    public async Task<ActionResult<List<PriceChangeLog>>> GetPriceChanges(string productId)
    {
        if (!IsUserAdmin())
        {
            return Forbid();
        }

        try
        {
            var logs = await _mongoService.PriceChangeLogs
                .Find(p => p.ProductId == productId)
                .SortByDescending(p => p.CreatedAt)
                .Limit(50)
                .ToListAsync();

            return Ok(logs);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Server error", error = ex.Message });
        }
    }
}
