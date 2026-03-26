using websocket.Hubs;
using websocket.AI;
using websocket.Configuration;
using shared.Configuration;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;
using DotNetEnv;

// =============================================================================
// ENVIRONMENT CONFIGURATION PRIORITY CHAIN (LOWEST → HIGHEST):
// =============================================================================
// 1. Schema Defaults (lowest priority - defined in code)
// 2. .env (global/static values - SAME across all environments)
// 3. .env.{Environment} (environment-specific overrides)
// 4. System Environment Variables (HIGHEST - Docker/system vars win!)
// =============================================================================
// IMPORTANT: NoClobber() ensures System ENV vars override .env files
// This allows Docker -e flags and other system ENV to take precedence
// =============================================================================

// Get environment from ASPNETCORE_ENVIRONMENT (or default to Development)
var aspnetCoreEnv = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";

Console.WriteLine($"[EnvConfig] Environment: {aspnetCoreEnv}");
Console.WriteLine($"[EnvConfig] Loading configuration files...");

// Load base .env file (global/static values)
// NoClobber() = System ENV vars will NOT be overwritten by .env files
Env.NoClobber().TraversePath().Load();

// Load environment-specific .env file
// This will override base .env values, but System ENV still wins
Env.NoClobber().TraversePath().Load($".env.{aspnetCoreEnv}");

// =============================================================================
// CENTRALIZED ENVCONFIG INITIALIZATION
// =============================================================================
// Register schema and initialize EnvConfig
// EnvConfig reads from System Environment (already loaded by DotNetEnv)
// and applies schema defaults for missing values
EnvConfig.DefineMany(WebSocketConfigSchema.GetAll());
EnvConfig.Initialize(validateOnLoad: true, verbose: true);

// Log configuration summary
Console.WriteLine($"[EnvConfig] Environment: {EnvConfig.Environment}");
Console.WriteLine($"[EnvConfig] Is Production: {EnvConfig.IsProduction}");
Console.WriteLine($"[EnvConfig] Is Development: {EnvConfig.IsDevelopment}");

// Now create the builder with environment variables already loaded
var builder = WebApplication.CreateBuilder(args);

// Configuration hierarchy (lowest to highest priority):
// 1. appsettings.json (default values)
// 2. appsettings.{Environment}.json (environment-specific)
// 3. User Secrets (development only, never in production)
// 4. Environment Variables (production deployment, highest priority)
builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);

// Only add User Secrets in development environment (optional: true for safety)
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true);
}

builder.Configuration.AddEnvironmentVariables(); // Environment variables override all JSON settings

// Add AI configuration with automatic secret resolution
builder.Services.Configure<AIOptions>(builder.Configuration.GetSection(AIOptions.SectionName));
builder.Services.Configure<MCPOptions>(builder.Configuration.GetSection(MCPOptions.SectionName));

// Add HttpClient for MCP client and AI service
builder.Services.AddHttpClient("MCP", client =>
{
    // Set timeout to 30 seconds for MCP API calls
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Add HttpClient with resilience policies for AI service
builder.Services.AddHttpClient("AI", client =>
{
    // Standard timeout: 15 minutes for all environments (local & cloud)
    client.Timeout = TimeSpan.FromSeconds(900);
})
// Configure Authorization header and BaseAddress from configuration
.ConfigureHttpClient((serviceProvider, client) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<AIOptions>>().Value;
    var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

    // Set BaseAddress with trailing slash for proper URL construction
    var baseUrl = options.ProviderBaseUrl;
    logger.LogInformation("HTTP Client 'AI' - Original ProviderBaseUrl: {BaseUrl}", baseUrl);

    // OpenAI-compatible providers typically use /v1 endpoint structure
    // Other providers (Ollama, local LLMs) may need stripping of /v1 suffix
    if (!baseUrl.Contains("/v1/", StringComparison.OrdinalIgnoreCase) &&
        !baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
    {
        // Strip /v1 and /chat suffixes for non-OpenAI-compatible providers
        baseUrl = baseUrl.Replace("/v1", "").Replace("/chat", "");
        logger.LogInformation("HTTP Client 'AI' - After stripping for non-OpenAI provider: {BaseUrl}", baseUrl);
    }
    // Ensure trailing slash for proper HttpClient behavior with relative URIs
    if (!baseUrl.EndsWith("/"))
    {
        baseUrl += "/";
    }
    client.BaseAddress = new Uri(baseUrl);

    logger.LogInformation("HTTP Client 'AI' - Final BaseAddress set to: {BaseAddress}", client.BaseAddress);

    if (!string.IsNullOrWhiteSpace(options.ProviderApiKey))
    {
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", options.ProviderApiKey);
        logger.LogInformation("HTTP Client 'AI' - Authorization header set");
    }
})
.AddStandardResilienceHandler(options =>
{
    // Retry policy: Retry on transient failures with exponential backoff
    options.Retry.MaxRetryAttempts = 3;
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.Delay = TimeSpan.FromSeconds(2);

    // Circuit breaker: Open circuit after consecutive failures
    // Note: SamplingDuration must be >= 2x AttemptTimeout (Polly requirement)
    options.CircuitBreaker.FailureRatio = 0.5;  // 50% failure rate triggers circuit break
    options.CircuitBreaker.MinimumThroughput = 5;  // At least 5 requests before breaking
    options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(1800);  // 30 min (2x 15min timeout)
    options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(60);

    // Timeout: 15 minutes standardized across all environments
    options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(900);  // Per-attempt timeout
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(900);  // Total timeout
});

// Register AI services
builder.Services.AddSingleton<MCPClientService>();
builder.Services.AddScoped<AIService>();

// Add SignalR services
builder.Services.AddSignalR()
    .AddJsonProtocol(options =>
    {
        // Use camelCase for property names (e.g., "icon" instead of "Icon") to match TypeScript/Vue expectations
        options.PayloadSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

// Add CORS for SignalR
builder.Services.AddCors(options =>
{
    options.AddPolicy("SignalRCors", policy =>
    {
        policy.AllowAnyHeader()
              .AllowAnyMethod()
              .SetIsOriginAllowed((host) => true)
              .AllowCredentials();
    });
});

var app = builder.Build();

// Initialize MCP client on startup
using (var scope = app.Services.CreateScope())
{
    var mcpClient = scope.ServiceProvider.GetRequiredService<MCPClientService>();
    await mcpClient.InitializeAsync();
}

app.UseHttpsRedirection();

// Use CORS
app.UseCors("SignalRCors");

// Health check endpoint
app.MapGet("/health", async (IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
{
    using var scope = serviceProvider.CreateScope();
    var aiService = scope.ServiceProvider.GetRequiredService<AIService>();
    var healthStatus = await aiService.CheckHealthAsync(cancellationToken);

    return Results.Json(new
    {
        status = healthStatus.IsHealthy ? "healthy" : "unhealthy",
        provider = healthStatus.ProviderUrl,
        model = healthStatus.Model,
        model_available = healthStatus.ModelAvailable,
        message = healthStatus.Message,
        timestamp = DateTime.UtcNow
    });
});

// Map SignalR Hub
app.MapHub<ChatHub>("/chathub");

// Serve static files (optional HTML client)
app.UseDefaultFiles();
app.UseStaticFiles();

// Fallback for SPA
app.MapFallbackToFile("index.html");

app.Run();
