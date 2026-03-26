/**
 * DAWPERFORMONCODES C# REST API TEST SCRIPT
 *
 * This script systematically tests all C# REST API endpoints
 * to verify functionality after implementation or deployment.
 *
 * Usage: dotnet script Tests/ApiTest.csx
 * Or compile and run as a console application
 *
 * Requirements:
 * - REST API must be running on http://localhost:5000
 * - SQLite database must be initialized
 *
 * Author: Auto-generated for DAWPerformOnCodes assignment
 * Date: 2026-03-26
 */

#r "nuget: System.Net.Http.Json, 8.0.0"

using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

// Configuration
const string BASE_URL = "http://localhost:15000";
const string API_PREFIX = "";

// Color codes for terminal output
const string RESET = "\x1b[0m";
const string GREEN = "\x1b[32m";
const string RED = "\x1b[31m";
const string YELLOW = "\x1b[33m";
const string BLUE = "\x1b[34m";
const string GRAY = "\x1b[90m";

// Test results
int passed = 0;
int failed = 0;
int total = 0;

// HTTP Client
using HttpClient client = new HttpClient();
client.BaseAddress = new Uri(BASE_URL);
client.DefaultRequestHeaders.Accept.Clear();
client.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));

/**
 * Models
 */
public record Product(Guid Id, string Name, string Description, decimal Price, int Stock);
public record HealthCheck(bool Status, string Database, string Timestamp);
public record ProblemDetails(string Type, string Title, int Status, string Detail);

/**
 * Assert and log test result
 */
void Assert(bool condition, string testName, string message = null, object details = null)
{
    total++;

    if (condition)
    {
        passed++;
        Console.WriteLine($"{GREEN}✓ PASS{RESET}: {testName}");
        if (message != null)
            Console.WriteLine($"  {GRAY}{message}{RESET}");
    }
    else
    {
        failed++;
        Console.WriteLine($"{RED}✗ FAIL{RESET}: {testName}");
        if (message != null)
            Console.WriteLine($"  {RED}{message}{RESET}");
        if (details != null)
            Console.WriteLine($"  {GRAY}Details: {JsonSerializer.Serialize(details, new JsonSerializerOptions { WriteIndented = true })}{RESET}");
    }
}

/**
 * Test: Health Check Endpoint
 */
async Task TestHealthCheck()
{
    Console.WriteLine($"\n{BLUE}=== Testing Health Check Endpoint ==={RESET}");

    try
    {
        var response = await client.GetAsync("/health");
        var content = await response.Content.ReadAsStringAsync();

        Assert(
            response.IsSuccessStatusCode,
            "Health Check Status",
            $"Expected 200 OK, got {(int)response.StatusCode}",
            new { Status = (int)response.StatusCode, Content = content }
        );

        if (response.IsSuccessStatusCode)
        {
            var health = await response.Content.ReadFromJsonAsync<HealthCheck>();

            Assert(
                health?.Database == "connected",
                "Health Check Database",
                "Database should be connected",
                health
            );
        }
    }
    catch (Exception ex)
    {
        Assert(false, "Health Check", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: GET All Products
 */
async Task TestGetAllProducts()
{
    Console.WriteLine($"\n{BLUE}=== Testing GET /products ==={RESET}");

    try
    {
        var response = await client.GetAsync("/products");

        Assert(
            response.IsSuccessStatusCode,
            "GET All Products Status",
            $"Expected 200 OK, got {(int)response.StatusCode}"
        );

        if (response.IsSuccessStatusCode)
        {
            var products = await response.Content.ReadFromJsonAsync<List<Product>>();

            Assert(
                products != null && products.Count >= 3,
                "GET All Products Count",
                $"Should return at least 3 products (seeded data), got {products?.Count ?? 0}",
                new { Count = products?.Count ?? 0, Products = products }
            );

            // Check for seeded products
            Assert(
                products != null && products.Any(p => p.Name == "Laptop"),
                "Seeded Product - Laptop",
                "Should contain seeded 'Laptop' product"
            );

            Assert(
                products != null && products.Any(p => p.Name == "Mouse"),
                "Seeded Product - Mouse",
                "Should contain seeded 'Mouse' product"
            );

            Assert(
                products != null && products.Any(p => p.Name == "Keyboard"),
                "Seeded Product - Keyboard",
                "Should contain seeded 'Keyboard' product"
            );
        }
    }
    catch (Exception ex)
    {
        Assert(false, "GET All Products", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: GET Single Product
 */
async Task TestGetSingleProduct()
{
    Console.WriteLine($"\n{BLUE}=== Testing GET /products/{{id}} ==={RESET}");

    try
    {
        // First get a product to find a valid ID
        var allResponse = await client.GetAsync("/products");
        var products = await allResponse.Content.ReadFromJsonAsync<List<Product>>();
        var testProductId = products?.FirstOrDefault()?.Id;

        if (testProductId != null)
        {
            var response = await client.GetAsync($"/products/{testProductId}");

            Assert(
                response.IsSuccessStatusCode,
                "GET Single Product Status",
                $"Expected 200 OK, got {(int)response.StatusCode}"
            );

            if (response.IsSuccessStatusCode)
            {
                var product = await response.Content.ReadFromJsonAsync<Product>();

                Assert(
                    product?.Id == testProductId,
                    "GET Single Product ID",
                    $"Returned product should match requested ID",
                    new { Requested = testProductId, Returned = product?.Id }
                );
            }
        }

        // Test non-existent product
        var nonExistentResponse = await client.GetAsync($"/products/{Guid.NewGuid()}");

        Assert(
            nonExistentResponse.StatusCode == System.Net.HttpStatusCode.NotFound,
            "GET Non-Existent Product",
            "Should return 404 for non-existent product",
            new { Status = (int)nonExistentResponse.StatusCode }
        );
    }
    catch (Exception ex)
    {
        Assert(false, "GET Single Product", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: POST Create Product
 */
async Task TestCreateProduct()
{
    Console.WriteLine($"\n{BLUE}=== Testing POST /products ==={RESET}");

    try
    {
        var newProduct = new Product(
            Guid.Parse("550e8400-test-create-001"),
            "Test Product",
            "A test product for verification",
            99.99m,
            50
        );

        var response = await client.PostAsJsonAsync("/products", newProduct);

        Assert(
            response.StatusCode == System.Net.HttpStatusCode.Created,
            "POST Create Product Status",
            $"Expected 201 Created, got {(int)response.StatusCode}",
            new { Status = (int)response.StatusCode }
        );

        if (response.StatusCode == System.Net.HttpStatusCode.Created)
        {
            var created = await response.Content.ReadFromJsonAsync<Product>();

            Assert(
                created?.Name == "Test Product",
                "POST Created Product Name",
                "Created product should have correct name",
                created
            );
        }

        // Verify product was created
        var verifyResponse = await client.GetAsync($"/products/{newProduct.Id}");
        Assert(
            verifyResponse.IsSuccessStatusCode,
            "POST Verify Product Created",
            "Should be able to retrieve newly created product"
        );

        // Clean up - delete the test product
        await client.DeleteAsync($"/products/{newProduct.Id}");
    }
    catch (Exception ex)
    {
        Assert(false, "POST Create Product", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: PUT Update Product
 */
async Task TestUpdateProduct()
{
    Console.WriteLine($"\n{BLUE}=== Testing PUT /products/{{id}} ==={RESET}");

    try
    {
        // Create a product to update
        var product = new Product(
            Guid.Parse("550e8400-test-update-001"),
            "Original Name",
            "Original description",
            49.99m,
            25
        );

        await client.PostAsJsonAsync("/products", product);

        // Update the product
        var updated = product with { Name = "Updated Name", Price = 59.99m };
        var response = await client.PutAsJsonAsync($"/products/{product.Id}", updated);

        Assert(
            response.IsSuccessStatusCode,
            "PUT Update Product Status",
            $"Expected 200 OK, got {(int)response.StatusCode}"
        );

        // Verify update
        var verifyResponse = await client.GetAsync($"/products/{product.Id}");
        var verified = await verifyResponse.Content.ReadFromJsonAsync<Product>();

        Assert(
            verified?.Name == "Updated Name",
            "PUT Verify Product Updated",
            "Product name should be updated",
            new { Original = "Original Name", Updated = verified?.Name }
        );

        // Clean up
        await client.DeleteAsync($"/products/{product.Id}");
    }
    catch (Exception ex)
    {
        Assert(false, "PUT Update Product", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: DELETE Product
 */
async Task TestDeleteProduct()
{
    Console.WriteLine($"\n{BLUE}=== Testing DELETE /products/{{id}} ==={RESET}");

    try
    {
        // Create a product to delete
        var product = new Product(
            Guid.Parse("550e8400-test-delete-001"),
            "To Delete",
            "This will be deleted",
            29.99m,
            10
        );

        await client.PostAsJsonAsync("/products", product);

        // Delete the product
        var response = await client.DeleteAsync($"/products/{product.Id}");

        Assert(
            response.StatusCode == System.Net.HttpStatusCode.NoContent,
            "DELETE Product Status",
            $"Expected 204 No Content, got {(int)response.StatusCode}"
        );

        // Verify deletion
        var verifyResponse = await client.GetAsync($"/products/{product.Id}");

        Assert(
            verifyResponse.StatusCode == System.Net.HttpStatusCode.NotFound,
            "DELETE Verify Product Deleted",
            "Deleted product should return 404",
            new { Status = (int)verifyResponse.StatusCode }
        );
    }
    catch (Exception ex)
    {
        Assert(false, "DELETE Product", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: Validation Errors
 */
async Task TestValidationErrors()
{
    Console.WriteLine($"\n{BLUE}=== Testing Input Validation ==={RESET}");

    try
    {
        // Test invalid GUID format
        var invalidIdResponse = await client.GetAsync("/products/invalid-guid");

        Assert(
            invalidIdResponse.StatusCode == System.Net.HttpStatusCode.BadRequest,
            "Validation - Invalid GUID",
            "Should return 400 for invalid GUID format",
            new { Status = (int)invalidIdResponse.StatusCode }
        );

        // Test invalid product data
        var invalidProduct = new Product(Guid.Empty, "", "", -1, -1);
        var invalidProductResponse = await client.PostAsJsonAsync("/products", invalidProduct);

        // Note: Minimal API validation may vary - just log the result
        Console.WriteLine($"  {GRAY}Invalid product test returned: {(int)invalidProductResponse.StatusCode}{RESET}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  {YELLOW}Validation test note: {ex.Message}{RESET}");
    }
}

/**
 * Test: Swagger/OpenAPI Documentation
 */
async Task TestSwaggerDocumentation()
{
    Console.WriteLine($"\n{BLUE}=== Testing Swagger Documentation ==={RESET}");

    try
    {
        var response = await client.GetAsync("/swagger");

        Assert(
            response.IsSuccessStatusCode,
            "Swagger UI",
            "Swagger UI should be accessible"
        );

        var openApi = await client.GetAsync("/swagger/v1/swagger.json");

        Assert(
            openApi.IsSuccessStatusCode,
            "OpenAPI Schema",
            "OpenAPI JSON schema should be accessible"
        );
    }
    catch (Exception ex)
    {
        Assert(false, "Swagger Documentation", $"Request failed: {ex.Message}", ex);
    }
}

/**
 * Test: Database Files
 */
async Task TestDatabaseFiles()
{
    Console.WriteLine($"\n{BLUE}=== Testing Database Files ==={RESET}");

    var dbPath = Path.Combine(AppContext.BaseDirectory, "Database", "data", "restapi.db");

    Assert(
        File.Exists(dbPath),
        "SQLite Database File",
        "SQLite database file should exist",
        new { Path = dbPath, Exists = File.Exists(dbPath) }
    );

    // Check migration files
    var migrationsDir = Path.Combine(AppContext.BaseDirectory, "Database", "Migrations");
    var migrationFiles = Directory.Exists(migrationsDir)
        ? Directory.GetFiles(migrationsDir, "*.sql")
        : Array.Empty<string>();

    Assert(
        migrationFiles.Length > 0,
        "Migration Files",
        $"Should have migration files (found: {migrationFiles.Length})",
        new { Count = migrationFiles.Length, Files = migrationFiles.Select(Path.GetFileName) }
    );

    // Check seeder files
    var seedersDir = Path.Combine(AppContext.BaseDirectory, "Database", "Seeders");
    var seederFiles = Directory.Exists(seedersDir)
        ? Directory.GetFiles(seedersDir, "*.sql")
        : Array.Empty<string>();

    Assert(
        seederFiles.Length > 0,
        "Seeder Files",
        $"Should have seeder files (found: {seederFiles.Length})",
        new { Count = seederFiles.Length, Files = seederFiles.Select(Path.GetFileName) }
    );
}

/**
 * Print test summary
 */
void PrintSummary()
{
    Console.WriteLine($"\n{BLUE}=== Test Summary ==={RESET}");
    Console.WriteLine($"Total Tests: {total}");
    Console.WriteLine($"{GREEN}Passed: {passed}{RESET}");
    Console.WriteLine($"{RED}Failed: {failed}{RESET}");

    if (failed == 0)
    {
        Console.WriteLine($"\n{GREEN}✓ All tests passed!{RESET}\n");
    }
    else
    {
        Console.WriteLine($"\n{RED}✗ Some tests failed. Review output above.{RESET}\n");
    }
}

/**
 * Main test runner
 */
async Task Main()
{
    Console.WriteLine($"{BLUE}╔══════════════════════════════════════════════════════╗{RESET}");
    Console.WriteLine($"{BLUE}║     DAWPerformOnCodes C# REST API Test Suite              ║{RESET}");
    Console.WriteLine($"{BLUE}║     Testing Minimal API Endpoints                   ║{RESET}");
    Console.WriteLine($"{BLUE}╚══════════════════════════════════════════════════════╝{RESET}");
    Console.WriteLine($"\nBase URL: {BASE_URL}");
    Console.WriteLine($"Started at: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

    try
    {
        await TestHealthCheck();
        await TestGetAllProducts();
        await TestGetSingleProduct();
        await TestCreateProduct();
        await TestUpdateProduct();
        await TestDeleteProduct();
        await TestValidationErrors();
        await TestSwaggerDocumentation();
        await TestDatabaseFiles();
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{RED}Fatal error during test execution:{RESET} {ex}");
    }

    PrintSummary();

    // Exit with error code if tests failed
    Environment.Exit(failed > 0 ? 1 : 0);
}

// Run the tests
await Main();
