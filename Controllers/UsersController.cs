using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UsersController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public UsersController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<User>> GetProfile()
    {
        var userId = User.FindFirst("id")?.Value;
        if (string.IsNullOrEmpty(userId)) return Unauthorized();

        var user = await _mongoService.Users.Find(u => u.Id == userId).FirstOrDefaultAsync();
        if (user == null) return NotFound();

        // Security: Don't return password
        user.Password = null;
        user.EmailVerificationToken = null;
        user.PasswordResetToken = null;

        return Ok(user);
    }
    
    // Admin list users
    [HttpGet]
    // [Authorize(Roles = "admin")]
    public async Task<ActionResult<List<User>>> GetAllUsers()
    {
        var users = await _mongoService.Users.Find(_ => true)
                                       .Project<User>(Builders<User>.Projection.Exclude(u => u.Password))
                                       .ToListAsync();
        return Ok(users);
    }
}
