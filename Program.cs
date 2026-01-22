using KeytShop.Backend.WebApi.Services;
using KeytShop.Backend.WebApi.Settings;
using KeytShop.Backend.WebApi.BackgroundServices;
using KeytShop.Backend.WebApi.Middleware;
using DotNetEnv;

Env.Load(); // Load .env file

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

// Configure DatabaseSettings
builder.Services.Configure<DatabaseSettings>(
    builder.Configuration.GetSection("DatabaseSettings"));
// Configure EmailSettings
builder.Services.Configure<EmailSettings>(
    builder.Configuration.GetSection("EmailSettings"));
// Configure JwtSettings
builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("JwtSettings"));
// Configure PayOSSettings
builder.Services.Configure<PayOSSettings>(
    builder.Configuration.GetSection("PayOSSettings"));
// Configure CloudinarySettings
builder.Services.Configure<CloudinarySettings>(
    builder.Configuration.GetSection("CloudinarySettings"));
// Configure GoogleSettings
builder.Services.Configure<GoogleSettings>(
    builder.Configuration.GetSection("GoogleSettings"));

// Register MongoDbService
builder.Services.AddSingleton<MongoDbService>();

// Register Services
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IUserLoginHistoryService, UserLoginHistoryService>();
builder.Services.AddHttpClient<IPayOSService, PayOSService>();
builder.Services.AddSingleton<ICloudinaryService, CloudinaryService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IChatGptAccountService, ChatGptAccountService>();
builder.Services.AddHttpClient<IEvidenceService, EvidenceService>();
builder.Services.AddScoped<IOrderEmailSchedulerService, OrderEmailSchedulerService>();

// Register Background Services
builder.Services.AddHostedService<OrderMonitorService>();
builder.Services.AddHostedService<SubscriptionSchedulerService>();

// Add Rate Limiting
builder.Services.AddCustomRateLimiting();

builder.Services.AddControllers();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy =>
        {
            policy.WithOrigins(
                    "http://localhost:5173",
                    "http://localhost:3000",
                    "http://localhost:5174",
                    "https://taphoakeyt.vercel.app"
                )
                .AllowAnyMethod()
                .AllowAnyHeader()
                .AllowCredentials();
        });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// app.UseHttpsRedirection(); // Disable for now to simplify local dev without certs

app.UseCors("AllowAll");

// Use Rate Limiting
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();

app.Run();
