using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UploadController : ControllerBase
{
    private readonly ICloudinaryService _cloudinaryService;

    public UploadController(ICloudinaryService cloudinaryService)
    {
        _cloudinaryService = cloudinaryService;
    }

    [HttpPost]
    // [Authorize] // Secure this in production
    public async Task<IActionResult> Upload(List<IFormFile> files)
    {
        if (files == null || files.Count == 0)
        {
            return BadRequest(new { message = "No files uploaded" });
        }

        try
        {
            var urls = await _cloudinaryService.UploadImagesAsync(files);
            return Ok(new 
            { 
                urls,
                message = "Upload successful" 
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = "Upload failed: " + ex.Message });
        }
    }
}
