using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class BannersController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public BannersController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    [HttpGet]
    public async Task<ActionResult<List<Banner>>> GetBanners()
    {
        var banners = await _mongoService.Banners.Find(b => b.IsActive)
                                         .SortBy(b => b.Order)
                                         .ToListAsync();
        return Ok(banners);
    }

    [HttpPost]
    // [Authorize(Roles = "admin")]
    public async Task<IActionResult> CreateBanner(Banner banner)
    {
        banner.CreatedAt = DateTime.UtcNow;
        banner.UpdatedAt = DateTime.UtcNow;
        await _mongoService.Banners.InsertOneAsync(banner);
        return CreatedAtAction(nameof(GetBanners), new { id = banner.Id }, banner);
    }
    
    [HttpDelete("{id}")]
    // [Authorize(Roles = "admin")]
    public async Task<IActionResult> DeleteBanner(string id)
    {
        await _mongoService.Banners.DeleteOneAsync(b => b.Id == id);
        return Ok(new { message = "Deleted" });
    }
}
