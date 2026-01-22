using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ReviewsController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public ReviewsController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    [HttpGet("product/{productId}")]
    public async Task<ActionResult<List<Review>>> GetProductReviews(string productId)
    {
        var reviews = await _mongoService.Reviews.Find(r => r.ProductId == productId && r.Status == "active")
                                         .SortByDescending(r => r.CreatedAt)
                                         .ToListAsync();
        return Ok(reviews);
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateReview(CreateReviewRequest request)
    {
        var userId = User.FindFirst("id")?.Value;
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        // Verify purchase (simplified)
        // In real app, check if user bought product
        
        var review = new Review
        {
            UserId = userId,
            ProductId = request.ProductId,
            OrderId = request.OrderId,
            Rating = request.Rating,
            Comment = request.Comment,
            Images = request.Images,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _mongoService.Reviews.InsertOneAsync(review);
        return Ok(review);
    }
}

public class CreateReviewRequest
{
    public string ProductId { get; set; } = string.Empty;
    public string OrderId { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public List<string> Images { get; set; } = new();
}
