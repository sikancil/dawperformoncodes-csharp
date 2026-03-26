using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Mvc;
using rest_api.Database;
using rest_api.MCP;
using rest_api.Configuration;
using shared.Configuration;
using System.ComponentModel.DataAnnotations;
using ModelContextProtocol.Server;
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
EnvConfig.DefineMany(RestApiConfigSchema.GetAll());
EnvConfig.Initialize(validateOnLoad: true, verbose: true);

// Log configuration summary
Console.WriteLine($"[EnvConfig] Environment: {EnvConfig.Environment}");
Console.WriteLine($"[EnvConfig] Is Production: {EnvConfig.IsProduction}");
Console.WriteLine($"[EnvConfig] Is Development: {EnvConfig.IsDevelopment}");

// Now create the builder with environment variables already loaded
var builder = WebApplication.CreateBuilder(args);

// Add database configuration
builder.Services.Configure<DatabaseOptions>(
    builder.Configuration.GetSection(DatabaseOptions.SectionName));

// Register database setup as singleton
builder.Services.AddSingleton<IDatabaseSetup, DatabaseSetup>();

// Add services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add Dependency Injection
builder.Services.AddScoped<IProductService, ProductService>();

// Add Problem Details for error handling
builder.Services.AddProblemDetails();

// Add HttpContextAccessor for MCP
builder.Services.AddHttpContextAccessor();

// Configure MCP Server with HTTP SSE transport
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithTools<ProductTools>();

var app = builder.Build();

// Initialize database (auto-setup migrations/seeders)
using (var scope = app.Services.CreateScope())
{
    var dbSetup = scope.ServiceProvider.GetRequiredService<IDatabaseSetup>();
    await dbSetup.InitializeAsync();
}

// Configure MCP Server with HTTP SSE transport
// This enables /mcp endpoint for Model Context Protocol clients
app.MapMcp();

// Configure pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseCors("AllowAll");
app.UseHttpsRedirection();

// API Endpoints
app.MapGet("/products", async (IProductService service) =>
{
    var products = await service.GetAllAsync();
    return Results.Ok(products);
})
.WithName("GetProducts")
.WithOpenApi();

app.MapGet("/products/{id:guid}", async (Guid id, IProductService service) =>
{
    var product = await service.GetByIdAsync(id);
    return product is not null ? Results.Ok(product) : Results.NotFound();
})
.WithName("GetProductById")
.WithOpenApi();

app.MapPost("/products", async (HttpContext context, IProductService service) =>
{
    Product? product;
    try
    {
        product = await context.Request.ReadFromJsonAsync<Product>();
    }
    catch (System.Text.Json.JsonException ex)
    {
        return Results.BadRequest(new { error = "Invalid JSON format", details = ex.Message });
    }

    if (product is null)
    {
        return Results.BadRequest(new { error = "Invalid request body" });
    }

    // Manual validation for properties that may have default values from incomplete JSON
    var errors = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(product.Name))
        errors["Name"] = new[] { "Name is required" };

    if (string.IsNullOrWhiteSpace(product.Description))
        errors["Description"] = new[] { "Description is required" };

    if (product.Price <= 0)
        errors["Price"] = new[] { "Price must be greater than 0" };

    if (product.Stock < 0)
        errors["Stock"] = new[] { "Stock cannot be negative" };

    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var validationResults = new List<ValidationResult>();
    var isValid = Validator.TryValidateObject(product, new ValidationContext(product), validationResults, true);

    if (!isValid)
    {
        var validationErrors = validationResults
            .GroupBy(v => v.MemberNames.FirstOrDefault() ?? "Error")
            .ToDictionary(
                g => g.Key,
                g => g.Select(v => v.ErrorMessage ?? "Validation failed").ToArray()
            );
        return Results.ValidationProblem(validationErrors!);
    }

    var created = await service.CreateAsync(product);
    return Results.Created($"/products/{created.Id}", created);
})
.WithName("CreateProduct")
.WithOpenApi();

app.MapPut("/products/{id:guid}", async (Guid id, HttpContext context, IProductService service) =>
{
    Product? product;
    try
    {
        product = await context.Request.ReadFromJsonAsync<Product>();
    }
    catch (System.Text.Json.JsonException ex)
    {
        return Results.BadRequest(new { error = "Invalid JSON format", details = ex.Message });
    }

    if (product is null)
    {
        return Results.BadRequest(new { error = "Invalid request body" });
    }

    if (id != product.Id)
        return Results.BadRequest(new { error = "ID mismatch" });

    // Manual validation for properties that may have default values from incomplete JSON
    var errors = new Dictionary<string, string[]>();

    if (string.IsNullOrWhiteSpace(product.Name))
        errors["Name"] = new[] { "Name is required" };

    if (string.IsNullOrWhiteSpace(product.Description))
        errors["Description"] = new[] { "Description is required" };

    if (product.Price <= 0)
        errors["Price"] = new[] { "Price must be greater than 0" };

    if (product.Stock < 0)
        errors["Stock"] = new[] { "Stock cannot be negative" };

    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var updated = await service.UpdateAsync(product);
    return updated is not null ? Results.Ok(updated) : Results.NotFound();
})
.WithName("UpdateProduct")
.WithOpenApi();

app.MapDelete("/products/{id:guid}", async (Guid id, IProductService service) =>
{
    var deleted = await service.DeleteAsync(id);
    return deleted ? Results.NoContent() : Results.NotFound();
})
.WithName("DeleteProduct")
.WithOpenApi();

// Reset Database - Restores to initial state with seeders
app.MapPost("/api/reset", async (IDatabaseSetup dbSetup) =>
{
    try
    {
        await dbSetup.ResetAsync();
        return Results.Ok(new { message = "Database reset successfully. All data restored to initial state.", timestamp = DateTime.UtcNow });
    }
    catch (Exception ex)
    {
        return Results.Problem(title: "Reset failed", detail: ex.Message, statusCode: 500);
    }
})
.WithName("ResetDatabase")
.WithOpenApi();

// Categories - Get all product categories
app.MapGet("/categories", async (IDatabaseSetup dbSetup) =>
{
    var categories = new List<object>();

    using var conn = dbSetup.GetConnection();
    var cmd = conn.CreateCommand();
    cmd.CommandText = "SELECT id, name, description FROM categories ORDER BY name";

    using (var reader = await cmd.ExecuteReaderAsync())
    {
        while (await reader.ReadAsync())
        {
            categories.Add(new
            {
                Id = reader.GetString(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? null : reader.GetString(2)
            });
        }
    }

    return Results.Ok(categories);
})
.WithName("GetCategories")
.WithOpenApi();

// Health Check
app.MapGet("/health", (IDatabaseSetup dbSetup) =>
{
    try
    {
        var conn = dbSetup.GetConnection();
        return Results.Ok(new { status = "healthy", database = "connected", timestamp = DateTime.UtcNow });
    }
    catch
    {
        return Results.Ok(new { status = "healthy", database = "disconnected", timestamp = DateTime.UtcNow });
    }
})
.WithName("HealthCheck")
.WithOpenApi();

app.Run();

// Models
public record Product(
    Guid Id,
    [Required] string Name,
    [Required] string Description,
    [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")] decimal Price,
    [Range(0, int.MaxValue, ErrorMessage = "Stock cannot be negative")] int Stock,
    string? CategoryId = null
);

// Service Interface
public interface IProductService
{
    Task<IEnumerable<Product>> GetAllAsync();
    Task<Product?> GetByIdAsync(Guid id);
    Task<Product> CreateAsync(Product product);
    Task<Product?> UpdateAsync(Product product);
    Task<bool> DeleteAsync(Guid id);
}

// Service Implementation with Parameterized Queries (SQL Injection Safe)
public class ProductService : IProductService
{
    private readonly IDatabaseSetup _dbSetup;

    public ProductService(IDatabaseSetup dbSetup)
    {
        _dbSetup = dbSetup;
    }

    public async Task<IEnumerable<Product>> GetAllAsync()
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, price, stock, category_id FROM products";

        var products = new List<Product>();
        using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                products.Add(new Product(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetDecimal(3),
                    reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5)
                ));
            }
        }
        return products;
    }

    public async Task<Product?> GetByIdAsync(Guid id)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, price, stock, category_id FROM products WHERE id = $id";

        // Parameterized query - SQL Injection Safe
        var param = cmd.CreateParameter();
        param.ParameterName = "$id";
        param.Value = id.ToString();
        cmd.Parameters.Add(param);

        using (var reader = await cmd.ExecuteReaderAsync())
        {
            if (await reader.ReadAsync())
            {
                return new Product(
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetDecimal(3),
                    reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5)
                );
            }
        }
        return null;
    }

    public async Task<Product> CreateAsync(Product product)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO products (id, name, description, price, stock) VALUES ($id, $name, $description, $price, $stock)";

        // Parameterized query - SQL Injection Safe
        cmd.Parameters.Add(CreateParameter(cmd, "$id", product.Id.ToString()));
        cmd.Parameters.Add(CreateParameter(cmd, "$name", product.Name));
        cmd.Parameters.Add(CreateParameter(cmd, "$description", product.Description));
        cmd.Parameters.Add(CreateParameter(cmd, "$price", product.Price));
        cmd.Parameters.Add(CreateParameter(cmd, "$stock", product.Stock));

        await cmd.ExecuteNonQueryAsync();
        return product;
    }

    public async Task<Product?> UpdateAsync(Product product)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE products SET name = $name, description = $description, price = $price, stock = $stock WHERE id = $id";

        // Parameterized query - SQL Injection Safe
        cmd.Parameters.Add(CreateParameter(cmd, "$id", product.Id.ToString()));
        cmd.Parameters.Add(CreateParameter(cmd, "$name", product.Name));
        cmd.Parameters.Add(CreateParameter(cmd, "$description", product.Description));
        cmd.Parameters.Add(CreateParameter(cmd, "$price", product.Price));
        cmd.Parameters.Add(CreateParameter(cmd, "$stock", product.Stock));

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows > 0 ? product : null;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM products WHERE id = $id";

        // Parameterized query - SQL Injection Safe
        var param = cmd.CreateParameter();
        param.ParameterName = "$id";
        param.Value = id.ToString();
        cmd.Parameters.Add(param);

        var rows = await cmd.ExecuteNonQueryAsync();
        return rows > 0;
    }

    // Helper method to create parameters
    private static SqliteParameter CreateParameter(SqliteCommand command, string name, object value)
    {
        var param = command.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        return param;
    }
}
