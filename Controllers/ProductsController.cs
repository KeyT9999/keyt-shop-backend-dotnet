using KeytShop.Backend.WebApi.DTOs;
using KeytShop.Backend.WebApi.Models;
using KeytShop.Backend.WebApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Security.Claims;

namespace KeytShop.Backend.WebApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ProductsController : ControllerBase
{
    private readonly MongoDbService _mongoService;

    public ProductsController(MongoDbService mongoService)
    {
        _mongoService = mongoService;
    }

    private bool IsUserAdmin()
    {
        // Check standard claims or custom logic
        if (User.Identity?.IsAuthenticated != true) return false;
        
        var adminClaim = User.FindFirst("admin");
        if (adminClaim != null && (adminClaim.Value == "true" || adminClaim.Value.ToLower() == "true"))
        {
            return true;
        }

        return false;
    }

    // GET: api/products
    [HttpGet]
    public async Task<ActionResult<IEnumerable<Product>>> GetProducts()
    {
        var products = await _mongoService.Products.Find(_ => true)
                                           .SortByDescending(p => p.CreatedAt)
                                           .ToListAsync();

        bool isAdmin = IsUserAdmin();

        if (!isAdmin)
        {
            foreach (var product in products)
            {
                if (product.IsPreloadedAccount && product.PreloadedAccounts != null)
                {
                    // Hide sensitive data
                    product.PreloadedAccounts = new List<PreloadedAccount>(); 
                }
            }
        }

        return Ok(products);
    }

    // GET: api/products/5
    [HttpGet("{id}")]
    public async Task<ActionResult<Product>> GetProduct(string id)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return BadRequest("Invalid ID format");
        }

        var product = await _mongoService.Products.Find(p => p.Id == id).FirstOrDefaultAsync();

        if (product == null)
        {
            return NotFound(new { message = "Product not found" });
        }

        bool isAdmin = IsUserAdmin();

        if (!isAdmin && product.IsPreloadedAccount && product.PreloadedAccounts != null)
        {
            product.PreloadedAccounts = new List<PreloadedAccount>();
        }

        return Ok(product);
    }

    // POST: api/products
    // [Authorize(Roles = "Admin")] // Uncomment when auth is fully set up
    [HttpPost]
    public async Task<ActionResult<Product>> CreateProduct(CreateProductRequest request)
    {
        // TODO: Enforce Admin check here

        var product = new Product
        {
            Name = request.Name,
            Price = request.Price,
            Currency = request.Currency,
            BillingCycle = request.BillingCycle,
            Category = request.Category,
            Stock = request.Stock,
            Status = request.Status,
            LowStockThreshold = request.LowStockThreshold,
            IsHot = request.IsHot,
            Promotion = request.Promotion,
            Description = request.Description,
            ImageUrl = request.ImageUrl,
            Images = request.Images,
            Features = request.Features,
            Options = request.Options.Select(o => new ProductOption { Name = o.Name, Price = o.Price }).ToList(),
            RequiredFields = request.RequiredFields.Select(f => new RequiredField 
            { 
                Label = f.Label, 
                Type = f.Type, 
                Placeholder = f.Placeholder, 
                Required = f.Required 
            }).ToList(),
            CompletionInstructions = request.CompletionInstructions,
            IsPreloadedAccount = request.IsPreloadedAccount,
            PreloadedAccounts = request.PreloadedAccounts.Select(a => new PreloadedAccount 
            { 
                Account = a.Account, 
                Used = a.Used 
            }).ToList(),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        // If preloaded account, sync stock
        if (product.IsPreloadedAccount)
        {
            product.Stock = product.PreloadedAccounts.Count(a => !a.Used);
        }

        if (string.IsNullOrEmpty(product.ImageUrl) && product.Images.Any())
        {
            product.ImageUrl = product.Images.First();
        }

        await _mongoService.Products.InsertOneAsync(product);

        return CreatedAtAction(nameof(GetProduct), new { id = product.Id }, product);
    }

    // PUT: api/products/5
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProduct(string id, UpdateProductRequest request)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return BadRequest("Invalid ID format");
        }

        var existingProduct = await _mongoService.Products.Find(p => p.Id == id).FirstOrDefaultAsync();
        if (existingProduct == null)
        {
            return NotFound(new { message = "Product not found" });
        }

        var oldPrice = existingProduct.Price;
        
        // Update fields if provided
        if (request.Name != null) existingProduct.Name = request.Name;
        if (request.Price.HasValue) existingProduct.Price = request.Price.Value;
        if (request.Currency != null) existingProduct.Currency = request.Currency;
        if (request.BillingCycle != null) existingProduct.BillingCycle = request.BillingCycle;
        if (request.Category != null) existingProduct.Category = request.Category;
        if (request.Stock.HasValue) existingProduct.Stock = request.Stock.Value;
        if (request.Status != null) existingProduct.Status = request.Status;
        if (request.LowStockThreshold.HasValue) existingProduct.LowStockThreshold = request.LowStockThreshold.Value;
        if (request.IsHot.HasValue) existingProduct.IsHot = request.IsHot.Value;
        if (request.Promotion != null) existingProduct.Promotion = request.Promotion;
        if (request.Description != null) existingProduct.Description = request.Description;
        if (request.ImageUrl != null) existingProduct.ImageUrl = request.ImageUrl;
        if (request.Images != null) 
        {
            existingProduct.Images = request.Images;
            if (existingProduct.Images.Any()) existingProduct.ImageUrl = existingProduct.Images.First();
        }
        if (request.Features != null) existingProduct.Features = request.Features;
        
        if (request.Options != null)
        {
             existingProduct.Options = request.Options.Select(o => new ProductOption { Name = o.Name, Price = o.Price }).ToList();
        }

        if (request.RequiredFields != null)
        {
             existingProduct.RequiredFields = request.RequiredFields.Select(f => new RequiredField { Label = f.Label, Type = f.Type, Placeholder = f.Placeholder, Required = f.Required }).ToList();
        }

        if (request.CompletionInstructions != null) existingProduct.CompletionInstructions = request.CompletionInstructions;
        
        if (request.IsPreloadedAccount.HasValue) existingProduct.IsPreloadedAccount = request.IsPreloadedAccount.Value;

        if (request.PreloadedAccounts != null)
        {
            // Logic to merge existing usage stats
            var newAccounts = request.PreloadedAccounts;
            var existingMap = existingProduct.PreloadedAccounts.Where(a => a.Used).ToDictionary(a => a.Account, a => a);

            existingProduct.PreloadedAccounts = newAccounts.Select(acc => 
            {
                if (existingMap.TryGetValue(acc.Account, out var existing))
                {
                    return existing;
                }
                return new PreloadedAccount { Account = acc.Account, Used = acc.Used };
            }).ToList();

            if (existingProduct.IsPreloadedAccount)
            {
                existingProduct.Stock = existingProduct.PreloadedAccounts.Count(a => !a.Used);
            }
        }

        existingProduct.UpdatedAt = DateTime.UtcNow;

        await _mongoService.Products.ReplaceOneAsync(p => p.Id == id, existingProduct);

        // Price Change Log
        if (request.Price.HasValue && request.Price.Value != oldPrice)
        {
            var log = new PriceChangeLog
            {
                ProductId = id,
                OldPrice = oldPrice,
                NewPrice = request.Price.Value,
                Currency = existingProduct.Currency,
                // ChangedBy = ... get from user,
                Reason = request.PriceChangeReason ?? "update_product"
            };
            await _mongoService.PriceChangeLogs.InsertOneAsync(log);
        }

        return Ok(new { message = "Update successful", product = existingProduct });
    }

    // DELETE: api/products/5
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProduct(string id)
    {
         if (!ObjectId.TryParse(id, out _))
        {
            return BadRequest("Invalid ID format");
        }

        var result = await _mongoService.Products.DeleteOneAsync(p => p.Id == id);

        if (result.DeletedCount == 0)
        {
            return NotFound(new { message = "Product not found" });
        }

        return Ok(new { message = "Deleted successfully" });
    }
}
