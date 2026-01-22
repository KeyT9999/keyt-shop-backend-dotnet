using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class CategoriesController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public CategoriesController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    [HttpGet]
    public async Task<ActionResult<List<Category>>> GetCategories()
    {
        var categories = await _mongoService.Categories.Find(_ => true).ToListAsync();
        return Ok(categories);
    }

    [HttpPost]
    // [Authorize(Roles = "admin")]
    public async Task<IActionResult> CreateCategory(Category category)
    {
        category.CreatedAt = DateTime.UtcNow;
        category.UpdatedAt = DateTime.UtcNow;
        await _mongoService.Categories.InsertOneAsync(category);
        return Ok(category);
    }
}
