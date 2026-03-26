using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Data.Sqlite;
using rest_api.Database;
using System.Globalization;
using System.Text;
using rest_api.MCP;

/// <summary>
/// Parameter mapping utilities for LLM compatibility.
/// Provides mapping between different parameter naming conventions.
/// </summary>
public static class ParameterMapper
{
    /// <summary>
    /// Maps snake_case parameter names to camelCase C# parameter names.
    /// Used for LLM compatibility when LLMs generate snake_case parameters.
    /// </summary>
    public static readonly Dictionary<string, string> SnakeCaseToCamelCase = new(StringComparer.OrdinalIgnoreCase)
    {
        { "category", "categoryId" },
        { "category_id", "categoryId" },
        { "categoryid", "categoryId" },
        { "sort_by", "sortBy" },
        { "sortby", "sortBy" },
        { "sort_order", "sortOrder" },
        { "sortorder", "sortOrder" },
        { "sort_direction", "sortOrder" },
        { "page_num", "page" },
        { "pagenumber", "page" },
        { "page_size", "limit" },
        { "pagesize", "limit" },
        { "max_results", "limit" }
    };

    /// <summary>
    /// Maps sort order values to standard format.
    /// </summary>
    public static readonly Dictionary<string, string> SortOrderMapping = new(StringComparer.OrdinalIgnoreCase)
    {
        { "ascending", "asc" },
        { "descending", "desc" },
        { "forward", "asc" },
        { "backward", "desc" },
        { "up", "asc" },
        { "down", "desc" },
        { "high_to_low", "desc" },
        { "low_to_high", "asc" },
        { "newest", "desc" },
        { "oldest", "asc" }
    };

    /// <summary>
    /// Attempts to map a parameter name to its canonical form.
    /// </summary>
    public static string MapParameterName(string parameterName)
    {
        if (SnakeCaseToCamelCase.TryGetValue(parameterName, out var mappedName))
        {
            return mappedName;
        }
        return parameterName;
    }

    /// <summary>
    /// Attempts to map a sort order value to its canonical form.
    /// </summary>
    public static string MapSortOrder(string? sortOrder)
    {
        if (string.IsNullOrEmpty(sortOrder))
            return "asc";

        if (SortOrderMapping.TryGetValue(sortOrder, out var mapped))
            return mapped;

        return sortOrder.ToLower() switch
        {
            "desc" or "descending" => "desc",
            "asc" or "ascending" => "asc",
            _ => "asc"
        };
    }

    /// <summary>
    /// Normalizes a category ID to lowercase.
    /// </summary>
    public static string NormalizeCategoryId(string? categoryId)
    {
        return categoryId?.ToLower().Trim() ?? string.Empty;
    }
}

/// <summary>
/// MCP Tools for Product CRUD operations.
/// These tools expose the existing Product API functionality to MCP clients (like AI/LLM services).
/// </summary>
[McpServerToolType]
public sealed class ProductTools
{
    private readonly IDatabaseSetup _dbSetup;
    private readonly ILogger<ProductTools> _logger;

    /// <summary>
    /// Constructor with dependency injection support.
    /// </summary>
    public ProductTools(IDatabaseSetup dbSetup, ILogger<ProductTools> logger)
    {
        _dbSetup = dbSetup;
        _logger = logger;
    }

    /// <summary>
    /// List all products in the catalog with optional filtering.
    /// MCP Tool: list_products
    /// </summary>
    [McpServerTool, Description("List products in the catalog with optional filtering by CATEGORY (exact match), PRICE (gte/lte) and STOCK QUANTITY (gte/lte), sorting, and pagination. COMPARISON OPERATORS: categoryId uses EXACT MATCH (case-insensitive), minPrice uses GTE (>=), maxPrice uses LTE (<=), minStock uses GTE (>=), maxStock uses LTE (<=). All comparisons are INCLUSIVE (boundary values are included for price/stock). Supports combined filters: 'electronics under $200', 'office products with stock between 10 and 100'. IMPORTANT: Use parameter names 'categoryId', 'sortBy', and 'sortOrder' (not snake_case).")]
    public async Task<string> ListProducts(
        [Description("Category ID for EXACT MATCH (case-insensitive, optional). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: categoryId='electronics' returns only products where category_id is exactly 'electronics' (not partial matches). Combines with price/stock filters for combined queries like 'electronics under $200'. Accepts alternative parameter names: 'category' or 'category_id'.")] string categoryId = "",
        [Description("Minimum price filter using GTE operator (price >= minPrice). Boundary values ARE INCLUDED. Example: minPrice=50 returns products with price >= $50 (includes $50). Use for 'products $50 and above', 'products from $50', 'minimum $50'.")] decimal minPrice = 0,
        [Description("Maximum price filter using LTE operator (price <= maxPrice). Boundary values ARE INCLUDED. Example: maxPrice=200 returns products with price <= $200 (includes $200). Use for 'products under $200' (includes $200), 'products up to $200', 'maximum $200'.")] decimal maxPrice = 0,
        [Description("Minimum stock filter using GTE operator (stock >= minStock). Boundary values ARE INCLUDED. Example: minStock=10 returns products with stock >= 10 (includes 10). Use for 'products with 10 or more in stock', 'stock 10+'.")] int minStock = 0,
        [Description("Maximum stock filter using LTE operator (stock <= maxStock). Boundary values ARE INCLUDED. Example: maxStock=20 returns products with stock <= 20 (includes 20). Use for 'low stock items (20 or less)', 'stock up to 20'.")] int maxStock = 0,
        [Description("Sort field: 'name', 'price', or 'stock' (default: 'name'). Parameter name is 'sortBy' not 'sort_by'")] string sortBy = "name",
        [Description("Sort order: 'asc' or 'desc' (default: 'asc'). Also accepts 'ascending'/'descending'. Parameter name is 'sortOrder' not 'sort_order'")] string sortOrder = "asc",
        [Description("Items per page (default: 50, max: 100)")] int limit = 50,
        [Description("Page number (default: 1)")] int page = 1,
        CancellationToken cancellationToken = default)
    {
        // Normalize parameters for LLM compatibility
        sortOrder = NormalizeSortOrder(sortOrder);
        categoryId = NormalizeCategoryId(categoryId);

        // Validate and auto-correct parameters
        if (limit < 1) limit = 50;
        if (limit > 100) limit = 100;
        if (page < 1) page = 1;

        var validSortFields = new[] { "name", "price", "stock" };
        if (!validSortFields.Contains(sortBy?.ToLower()))
        {
            sortBy = "name";
        }

        var sortDir = sortOrder.ToUpper() == "DESC" ? "DESC" : "ASC";
        var offset = (page - 1) * limit;

        var products = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();

        // Build dynamic SQL with filters
        var sql = "SELECT id, name, description, price, stock, category_id FROM products";
        var whereConditions = new List<string>();

        if (minPrice > 0)
        {
            whereConditions.Add("price >= $minPrice");
        }

        if (maxPrice > 0)
        {
            whereConditions.Add("price <= $maxPrice");
        }

        if (minStock > 0)
        {
            whereConditions.Add("stock >= $minStock");
        }

        if (maxStock > 0)
        {
            whereConditions.Add("stock <= $maxStock");
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            whereConditions.Add("LOWER(category_id) = LOWER($categoryId)");
        }

        if (whereConditions.Count > 0)
        {
            sql += " WHERE " + string.Join(" AND ", whereConditions);
        }

        sql += $" ORDER BY {sortBy.ToLower()} {sortDir}";
        sql += " LIMIT $limit OFFSET $offset";

        cmd.CommandText = sql;

        // Add parameters
        if (minPrice > 0)
        {
            var param = cmd.CreateParameter();
            param.ParameterName = "$minPrice";
            param.Value = minPrice;
            cmd.Parameters.Add(param);
        }

        if (maxPrice > 0)
        {
            var param = cmd.CreateParameter();
            param.ParameterName = "$maxPrice";
            param.Value = maxPrice;
            cmd.Parameters.Add(param);
        }

        if (minStock > 0)
        {
            var param = cmd.CreateParameter();
            param.ParameterName = "$minStock";
            param.Value = minStock;
            cmd.Parameters.Add(param);
        }

        if (maxStock > 0)
        {
            var param = cmd.CreateParameter();
            param.ParameterName = "$maxStock";
            param.Value = maxStock;
            cmd.Parameters.Add(param);
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            cmd.Parameters.Add(CreateParameter(cmd, "$categoryId", categoryId));
        }

        var limitParam = cmd.CreateParameter();
        limitParam.ParameterName = "$limit";
        limitParam.Value = limit;
        cmd.Parameters.Add(limitParam);

        var offsetParam = cmd.CreateParameter();
        offsetParam.ParameterName = "$offset";
        offsetParam.Value = offset;
        cmd.Parameters.Add(offsetParam);

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                products.Add(new
                {
                    id = reader.GetGuid(0).ToString(),
                    name = reader.GetString(1),
                    description = reader.GetString(2),
                    price = reader.GetDecimal(3),
                    stock = reader.GetInt32(4),
                    category_id = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }
        }

        // Get total count (respecting filters) for pagination info
        var totalCmd = conn.CreateCommand();
        var countSql = "SELECT COUNT(*) FROM products";
        if (whereConditions.Count > 0)
        {
            countSql += " WHERE " + string.Join(" AND ", whereConditions);
        }
        totalCmd.CommandText = countSql;

        if (minPrice > 0)
        {
            var param = totalCmd.CreateParameter();
            param.ParameterName = "$minPrice";
            param.Value = minPrice;
            totalCmd.Parameters.Add(param);
        }

        if (maxPrice > 0)
        {
            var param = totalCmd.CreateParameter();
            param.ParameterName = "$maxPrice";
            param.Value = maxPrice;
            totalCmd.Parameters.Add(param);
        }

        if (minStock > 0)
        {
            var param = totalCmd.CreateParameter();
            param.ParameterName = "$minStock";
            param.Value = minStock;
            totalCmd.Parameters.Add(param);
        }

        if (maxStock > 0)
        {
            var param = totalCmd.CreateParameter();
            param.ParameterName = "$maxStock";
            param.Value = maxStock;
            totalCmd.Parameters.Add(param);
        }

        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            totalCmd.Parameters.Add(CreateParameter(totalCmd, "$categoryId", categoryId));
        }

        var total = 0;
        using (var reader = await totalCmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                total = reader.GetInt32(0);
            }
        }

        var result = new
        {
            products,
            pagination = new
            {
                page,
                limit,
                total,
                pages = (int)Math.Ceiling((double)total / limit)
            },
            filters = new
            {
                categoryId = !string.IsNullOrWhiteSpace(categoryId) ? categoryId : null,
                minPrice,
                maxPrice,
                minStock,
                maxStock
            }
        };

        _logger.LogInformation("Listed {Count} products via MCP (categoryId={CategoryId}, minPrice={MinPrice}, maxPrice={MaxPrice}, minStock={MinStock}, maxStock={MaxStock}, page={Page})", products.Count, categoryId, minPrice, maxPrice, minStock, maxStock, page);

        // For large datasets (>30 items), use CSV format for token efficiency
        // For smaller datasets, use JSON for better structure
        if (products.Count > 30)
        {
            return FormatHelper.FormatProductsAsCsv(products);
        }
        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Get a specific product by ID.
    /// MCP Tool: get_product
    /// </summary>
    [McpServerTool, Description("Get detailed information about a specific product by its GUID ID")]
    public async Task<string> GetProduct(
        [Description("The product GUID (e.g., '550e8400-e29b-41d4-a716-446655440001')")] string id,
        CancellationToken cancellationToken = default)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, description, price, stock FROM products WHERE id = $id";

        var param = cmd.CreateParameter();
        param.ParameterName = "$id";
        param.Value = id;
        cmd.Parameters.Add(param);

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                var product = new
                {
                    id = reader.GetGuid(0).ToString(),
                    name = reader.GetString(1),
                    description = reader.GetString(2),
                    price = reader.GetDecimal(3),
                    stock = reader.GetInt32(4)
                };
                _logger.LogInformation("Retrieved product {ProductId} via MCP", id);
                return JsonSerializer.Serialize(product, new JsonSerializerOptions { WriteIndented = true });
            }
        }

        _logger.LogWarning("Product {ProductId} not found via MCP", id);
        return JsonSerializer.Serialize(new { error = "Product not found" }, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Create a new product.
    /// MCP Tool: create_product
    /// </summary>
    [McpServerTool, Description("Create a new product with the provided details")]
    public async Task<string> CreateProduct(
        [Description("Product name")] string name,
        [Description("Product description")] string description,
        [Description("Product price (must be greater than 0)")] decimal price,
        [Description("Stock quantity (must be 0 or greater)")] int stock,
        CancellationToken cancellationToken = default)
    {
        // Validation with Zod-like error messages
        var nameError = ValidationHelper.ValidateRequired(name, "name", "Product name");
        if (nameError != null) return nameError;

        var priceError = ValidationHelper.ValidatePositive(price, "price", "Product price");
        if (priceError != null) return priceError;

        var stockError = ValidationHelper.ValidateNonNegative(stock, "stock", "Stock quantity");
        if (stockError != null) return stockError;

        var newId = Guid.NewGuid();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO products (id, name, description, price, stock) VALUES ($id, $name, $description, $price, $stock)";

        cmd.Parameters.Add(CreateParameter(cmd, "$id", newId.ToString()));
        cmd.Parameters.Add(CreateParameter(cmd, "$name", name));
        cmd.Parameters.Add(CreateParameter(cmd, "$description", description));
        cmd.Parameters.Add(CreateParameter(cmd, "$price", price));
        cmd.Parameters.Add(CreateParameter(cmd, "$stock", stock));

        await cmd.ExecuteNonQueryAsync(cancellationToken);

        var product = new
        {
            id = newId.ToString(),
            name,
            description,
            price,
            stock
        };

        _logger.LogInformation("Created product {ProductId} via MCP", newId);
        return ValidationHelper.SuccessResponse(product);
    }

    /// <summary>
    /// Update an existing product.
    /// MCP Tool: update_product
    /// </summary>
    [McpServerTool, Description("Update an existing product's information")]
    public async Task<string> UpdateProduct(
        [Description("Product GUID to update")] string id,
        [Description("New product name")] string name,
        [Description("New product description")] string description,
        [Description("New product price")] decimal price,
        [Description("New stock quantity")] int stock,
        CancellationToken cancellationToken = default)
    {
        // Validation with Zod-like error messages
        var idError = ValidationHelper.ValidateGuid(id, "id", "Product ID");
        if (idError != null) return idError;

        var priceError = ValidationHelper.ValidatePositive(price, "price", "Product price");
        if (priceError != null) return priceError;

        var stockError = ValidationHelper.ValidateNonNegative(stock, "stock", "Stock quantity");
        if (stockError != null) return stockError;

        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE products SET name = $name, description = $description, price = $price, stock = $stock WHERE id = $id";

        cmd.Parameters.Add(CreateParameter(cmd, "$id", id));
        cmd.Parameters.Add(CreateParameter(cmd, "$name", name));
        cmd.Parameters.Add(CreateParameter(cmd, "$description", description));
        cmd.Parameters.Add(CreateParameter(cmd, "$price", price));
        cmd.Parameters.Add(CreateParameter(cmd, "$stock", stock));

        var rows = await cmd.ExecuteNonQueryAsync(cancellationToken);

        if (rows > 0)
        {
            _logger.LogInformation("Updated product {ProductId} via MCP", id);
            var product = new { id, name, description, price, stock };
            return ValidationHelper.SuccessResponse(product);
        }

        _logger.LogWarning("Product {ProductId} not found for update via MCP", id);
        return ValidationHelper.ValidationError("id", "Product not found", id);
    }

    /// <summary>
    /// Delete a product.
    /// MCP Tool: delete_product
    /// </summary>
    [McpServerTool, Description("Delete a product by its GUID ID")]
    public async Task<string> DeleteProduct(
        [Description("Product GUID to delete")] string id,
        CancellationToken cancellationToken = default)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM products WHERE id = $id";

        var param = cmd.CreateParameter();
        param.ParameterName = "$id";
        param.Value = id;
        cmd.Parameters.Add(param);

        var rows = await cmd.ExecuteNonQueryAsync(cancellationToken);

        if (rows > 0)
        {
            _logger.LogInformation("Deleted product {ProductId} via MCP", id);
            return JsonSerializer.Serialize(new { success = true, message = $"Product {id} deleted" }, new JsonSerializerOptions { WriteIndented = true });
        }

        _logger.LogWarning("Product {ProductId} not found for deletion via MCP", id);
        return JsonSerializer.Serialize(new { error = "Product not found" }, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Get all categories.
    /// MCP Tool: get_all_categories
    /// </summary>
    [McpServerTool, Description("Get all product categories with their details")]
    public async Task<string> GetAllCategories(CancellationToken cancellationToken = default)
    {
        var categories = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, description FROM categories ORDER BY name";

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                categories.Add(new
                {
                    id = reader.GetString(0),
                    name = reader.GetString(1),
                    description = reader.IsDBNull(2) ? null : reader.GetString(2)
                });
            }
        }

        _logger.LogInformation("Listed {Count} categories via MCP", categories.Count);
        return JsonSerializer.Serialize(categories, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Search for categories by name.
    /// MCP Tool: search_categories
    /// </summary>
    [McpServerTool, Description("Search for categories by name (partial match)")]
    public async Task<string> SearchCategories(
        [Description("Search query for category name")] string query,
        CancellationToken cancellationToken = default)
    {
        var categories = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, description FROM categories WHERE name LIKE $query ORDER BY name";

        cmd.Parameters.Add(CreateParameter(cmd, "$query", $"%{query}%"));

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                categories.Add(new
                {
                    id = reader.GetString(0),
                    name = reader.GetString(1),
                    description = reader.IsDBNull(2) ? null : reader.GetString(2)
                });
            }
        }

        _logger.LogInformation("Found {Count} categories matching '{Query}' via MCP", categories.Count, query);
        return JsonSerializer.Serialize(categories, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Get aggregated statistics for all categories.
    /// MCP Tool: get_category_statistics
    /// Provides pre-aggregated data including total stock, product count, and price ranges per category.
    /// Also includes a grand total row with overall statistics across all categories.
    /// This tool helps LLMs answer questions about category totals without requiring manual aggregation.
    /// </summary>
    [McpServerTool, Description("Get aggregated statistics for all categories including total stock (SUM), product count, minimum price, maximum price, and average price. Includes a 'ALL_CATEGORIES' summary row with pre-computed grand totals. Use this tool when users ask for 'total stock', 'category totals', 'stock levels', or any aggregated category data.")]
    public async Task<string> GetCategoryStatistics(CancellationToken cancellationToken = default)
    {
        var statistics = new List<object>();
        long grandTotalStock = 0;
        int grandTotalProducts = 0;
        decimal grandMinPrice = decimal.MaxValue;
        decimal grandMaxPrice = 0;
        decimal grandAvgSum = 0;
        int categoryCount = 0;

        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();

        // Query to get aggregated statistics per category
        cmd.CommandText = @"
            SELECT
                c.id as category_id,
                c.name as category_name,
                c.description as category_description,
                COUNT(p.id) as product_count,
                COALESCE(SUM(p.stock), 0) as total_stock,
                COALESCE(MIN(p.price), 0) as min_price,
                COALESCE(MAX(p.price), 0) as max_price,
                COALESCE(ROUND(AVG(p.price), 2), 0) as avg_price
            FROM categories c
            LEFT JOIN products p ON LOWER(c.id) = LOWER(p.category_id)
            GROUP BY c.id, c.name, c.description
            ORDER BY c.name";

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var totalStock = reader.GetInt64(4);
                var productCount = reader.GetInt32(3);
                var minPrice = reader.GetDecimal(5);
                var maxPrice = reader.GetDecimal(6);
                var avgPrice = reader.GetDecimal(7);

                // Accumulate for grand totals
                grandTotalStock += totalStock;
                grandTotalProducts += productCount;
                if (minPrice > 0 && minPrice < grandMinPrice) grandMinPrice = minPrice;
                if (maxPrice > grandMaxPrice) grandMaxPrice = maxPrice;
                if (avgPrice > 0) grandAvgSum += avgPrice;
                categoryCount++;

                statistics.Add(new
                {
                    categoryId = reader.GetString(0),
                    categoryName = reader.GetString(1),
                    categoryDescription = reader.IsDBNull(2) ? null : reader.GetString(2),
                    productCount = productCount,
                    totalStock = totalStock,
                    minPrice = minPrice,
                    maxPrice = maxPrice,
                    avgPrice = avgPrice
                });
            }
        }

        // Add grand total summary row
        statistics.Add(new
        {
            categoryId = "ALL_CATEGORIES",
            categoryName = "ALL CATEGORIES",
            categoryDescription = "Grand total across all categories",
            productCount = grandTotalProducts,
            totalStock = grandTotalStock,
            minPrice = grandMinPrice == decimal.MaxValue ? 0 : grandMinPrice,
            maxPrice = grandMaxPrice,
            avgPrice = categoryCount > 0 ? Math.Round(grandAvgSum / categoryCount, 2) : 0
        });

        _logger.LogInformation("Retrieved statistics for {Count} categories plus grand total via MCP", statistics.Count);
        return JsonSerializer.Serialize(statistics, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Get products in a specific category with pagination.
    /// MCP Tool: get_products_by_category
    /// </summary>
    [McpServerTool, Description("Get products in a specific category with sorting and pagination. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive). Only products where category_id EXACTLY equals the categoryId parameter will be returned. IMPORTANT: Use parameter name 'categoryId' (not 'category'). Use lowercase category IDs like 'electronics', 'office', 'accessories', 'furniture', 'software'. NOTE: This tool does NOT filter by price or stock - use list_products for that.")]
    public async Task<string> GetProductsByCategory(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: categoryId='electronics' returns only products where category_id is exactly 'electronics' (not partial matches).")] string categoryId,
        [Description("Sort field: 'name', 'price', or 'stock' (default: 'name')")] string sortBy = "name",
        [Description("Sort order: 'asc' or 'desc' (default: 'asc'). Also accepts 'ascending'/'descending'")] string sortOrder = "asc",
        [Description("Items per page (default: 10, max: 100)")] int limit = 10,
        [Description("Page number for pagination (default: 1)")] int page = 1,
        CancellationToken cancellationToken = default)
    {
        // Normalize parameters for LLM compatibility
        categoryId = NormalizeCategoryId(categoryId);
        sortOrder = NormalizeSortOrder(sortOrder);

        // Validation with auto-correction for optional parameters
        var categoryError = ValidationHelper.ValidateRequired(categoryId, "categoryId", "Category ID");
        if (categoryError != null) return categoryError;

        // Auto-correct invalid values to defaults (with logging)
        if (limit < 1 || limit > 100)
        {
            _logger.LogWarning("Invalid limit value {Limit}, using default", limit);
            limit = Math.Clamp(limit, 1, 100);
        }
        if (page < 1)
        {
            _logger.LogWarning("Invalid page value {Page}, using default", page);
            page = 1;
        }

        // Validate and correct sort field
        var validSortFields = new[] { "name", "price", "stock" };
        if (!validSortFields.Contains(sortBy?.ToLower()))
        {
            _logger.LogWarning("Invalid sortBy {SortBy}, using default", sortBy);
            sortBy = "name";
        }

        // Validate and correct sort order
        var validSortOrders = new[] { "asc", "desc" };
        if (!validSortOrders.Contains(sortOrder?.ToLower()))
        {
            _logger.LogWarning("Invalid sortOrder {SortOrder}, using default", sortOrder);
            sortOrder = "asc";
        }

        var offset = (page - 1) * limit;
        var sortField = sortBy.ToLower();
        var sortDir = sortOrder.ToUpper() == "DESC" ? "DESC" : "ASC";

        var products = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();

        // Use LOWER() for case-insensitive category matching
        cmd.CommandText = $@"
            SELECT id, name, description, price, stock, category_id
            FROM products
            WHERE LOWER(category_id) = LOWER($categoryId)
            ORDER BY {sortField} {sortDir}
            LIMIT $limit OFFSET $offset";

        cmd.Parameters.Add(CreateParameter(cmd, "$categoryId", categoryId));
        cmd.Parameters.Add(CreateParameter(cmd, "$limit", limit));
        cmd.Parameters.Add(CreateParameter(cmd, "$offset", offset));

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                products.Add(new
                {
                    id = reader.GetGuid(0).ToString(),
                    name = reader.GetString(1),
                    description = reader.GetString(2),
                    price = reader.GetDecimal(3),
                    stock = reader.GetInt32(4),
                    category_id = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }
        }

        // Get total count for pagination
        var totalCmd = conn.CreateCommand();
        totalCmd.CommandText = "SELECT COUNT(*) FROM products WHERE LOWER(category_id) = LOWER($categoryId)";
        totalCmd.Parameters.Add(CreateParameter(totalCmd, "$categoryId", categoryId));

        var total = 0;
        using (var reader = await totalCmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                total = reader.GetInt32(0);
            }
        }

        var result = new
        {
            category_id = categoryId,
            products,
            pagination = new
            {
                page,
                limit,
                total,
                pages = (int)Math.Ceiling((double)total / limit)
            }
        };

        _logger.LogInformation("Retrieved {Count} products in category {CategoryId} (page {Page}) via MCP", products.Count, categoryId, page);
        return ValidationHelper.SuccessResponse(result);
    }

    /// <summary>
    /// Get all products in a category (no pagination).
    /// MCP Tool: get_all_products_in_category
    /// </summary>
    [McpServerTool, Description("Get all products in a specific category without pagination. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive). Only products where category_id EXACTLY equals the categoryId parameter will be returned. IMPORTANT: Use parameter name 'categoryId' (not 'category'). Use lowercase category IDs. NOTE: This tool does NOT filter by price or stock - use list_products for that.")]
    public async Task<string> GetAllProductsInCategory(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: categoryId='electronics' returns only products where category_id is exactly 'electronics' (not partial matches).")] string categoryId,
        CancellationToken cancellationToken = default)
    {
        // Normalize parameters for LLM compatibility
        categoryId = NormalizeCategoryId(categoryId);

        var products = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        // Use LOWER() for case-insensitive category matching
        cmd.CommandText = "SELECT id, name, description, price, stock FROM products WHERE LOWER(category_id) = LOWER($categoryId) ORDER BY name";

        cmd.Parameters.Add(CreateParameter(cmd, "$categoryId", categoryId));

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                products.Add(new
                {
                    id = reader.GetGuid(0).ToString(),
                    name = reader.GetString(1),
                    description = reader.GetString(2),
                    price = reader.GetDecimal(3),
                    stock = reader.GetInt32(4)
                });
            }
        }

        _logger.LogInformation("Retrieved {Count} products in category {CategoryId} via MCP", products.Count, categoryId);

        // For large datasets (>30 items), use CSV format for token efficiency
        if (products.Count > 30)
        {
            return FormatHelper.FormatProductsAsCsv(products);
        }
        return JsonSerializer.Serialize(products, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Search products with sorting and pagination.
    /// MCP Tool: search_products
    /// </summary>
    [McpServerTool, Description("Search products by name with sorting and pagination. IMPORTANT: Use parameter names 'sortBy' and 'sortOrder' (not snake_case).")]
    public async Task<string> SearchProducts(
        [Description("Search query for product name (partial match)")] string query,
        [Description("Sort field: 'name', 'price', or 'stock' (default: 'name'). Parameter name is 'sortBy' not 'sort_by'")] string sortBy = "name",
        [Description("Sort order: 'asc' or 'desc' (default: 'asc'). Also accepts 'ascending'/'descending'. Parameter name is 'sortOrder' not 'sort_order'")] string sortOrder = "asc",
        [Description("Items per page (default: 10, max: 100)")] int limit = 10,
        [Description("Page number (default: 1)")] int page = 1,
        CancellationToken cancellationToken = default)
    {
        // Normalize parameters for LLM compatibility
        sortOrder = NormalizeSortOrder(sortOrder);

        // Validation
        if (limit < 1) limit = 10;
        if (limit > 100) limit = 100;
        if (page < 1) page = 1;
        if (string.IsNullOrEmpty(sortBy)) sortBy = "name";
        if (string.IsNullOrEmpty(sortOrder)) sortOrder = "asc";

        var offset = (page - 1) * limit;

        var products = new List<object>();
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();

        // Build dynamic SQL for sorting
        var validSortFields = new[] { "name", "price", "stock" };
        var sortField = validSortFields.Contains(sortBy.ToLower()) ? sortBy.ToLower() : "name";
        var sortDir = sortOrder.ToLower() == "desc" ? "DESC" : "ASC";

        cmd.CommandText = $@"
            SELECT id, name, description, price, stock, category_id
            FROM products
            WHERE name LIKE $query
            ORDER BY {sortField} {sortDir}
            LIMIT $limit OFFSET $offset";

        cmd.Parameters.Add(CreateParameter(cmd, "$query", $"%{query}%"));
        cmd.Parameters.Add(CreateParameter(cmd, "$limit", limit));
        cmd.Parameters.Add(CreateParameter(cmd, "$offset", offset));

        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                products.Add(new
                {
                    id = reader.GetGuid(0).ToString(),
                    name = reader.GetString(1),
                    description = reader.GetString(2),
                    price = reader.GetDecimal(3),
                    stock = reader.GetInt32(4),
                    category_id = reader.IsDBNull(5) ? null : reader.GetString(5)
                });
            }
        }

        // Get total count for pagination
        var totalCmd = conn.CreateCommand();
        totalCmd.CommandText = "SELECT COUNT(*) FROM products WHERE name LIKE $query";
        totalCmd.Parameters.Add(CreateParameter(totalCmd, "$query", $"%{query}%"));

        var total = 0;
        using (var reader = await totalCmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                total = reader.GetInt32(0);
            }
        }

        var result = new
        {
            query,
            products,
            pagination = new
            {
                page,
                limit,
                total,
                pages = (int)Math.Ceiling((double)total / limit)
            }
        };

        _logger.LogInformation("Found {Count} products matching '{Query}' (page {Page}) via MCP", products.Count, query, page);
        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Count all products.
    /// MCP Tool: count_products
    /// </summary>
    [McpServerTool, Description("Count the total number of products in the catalog")]
    public async Task<string> CountProducts(CancellationToken cancellationToken = default)
    {
        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) as total FROM products";

        var total = 0;
        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                total = reader.GetInt32(0);
            }
        }

        var result = new { total, message = $"Total products: {total}" };
        _logger.LogInformation("Counted {Total} products via MCP", total);
        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Count products in a category.
    /// MCP Tool: count_products_in_category
    /// </summary>
    [McpServerTool, Description("Count the number of products in a specific category. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive). Only products where category_id EXACTLY equals the categoryId parameter will be counted. IMPORTANT: Use parameter name 'categoryId' (not 'category'). Use lowercase category IDs.")]
    public async Task<string> CountProductsInCategory(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be counted. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: categoryId='electronics' counts only products where category_id is exactly 'electronics'.")] string categoryId,
        CancellationToken cancellationToken = default)
    {
        // Normalize parameters for LLM compatibility
        categoryId = NormalizeCategoryId(categoryId);

        using var conn = _dbSetup.GetConnection();
        var cmd = conn.CreateCommand();
        // Use LOWER() for case-insensitive category matching
        cmd.CommandText = "SELECT COUNT(*) as total FROM products WHERE LOWER(category_id) = LOWER($categoryId)";

        cmd.Parameters.Add(CreateParameter(cmd, "$categoryId", categoryId));

        var total = 0;
        using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            if (await reader.ReadAsync(cancellationToken))
            {
                total = reader.GetInt32(0);
            }
        }

        var result = new
        {
            category_id = categoryId,
            total,
            message = $"Total products in category '{categoryId}': {total}"
        };
        _logger.LogInformation("Counted {Total} products in category {CategoryId} via MCP", total, categoryId);
        return JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Helper method to create SQLite parameters
    /// </summary>
    private static SqliteParameter CreateParameter(SqliteCommand command, string name, object value)
    {
        var param = command.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        return param;
    }

    /// <summary>
    /// Normalize sort order value to accept both "asc"/"desc" and "ascending"/"descending"
    /// </summary>
    private static string NormalizeSortOrder(string? sortOrder)
    {
        return ParameterMapper.MapSortOrder(sortOrder);
    }

    /// <summary>
    /// Normalize category ID to lowercase and trim for database compatibility
    /// </summary>
    private static string NormalizeCategoryId(string? categoryId)
    {
        return ParameterMapper.NormalizeCategoryId(categoryId);
    }

    // ========================================================================
    // LLM-COMPATIBILITY OVERLOADS
    // These methods provide alternative parameter names that LLMs may use
    // (snake_case, shorter names, etc.) and delegate to the main implementations
    // ========================================================================

    /// <summary>
    /// LLM-COMPATIBILITY OVERLOAD: Get products by category with snake_case parameters.
    /// Delegates to GetProductsByCategory with converted parameter names.
    /// MCP Tool: get_products_by_category_snake (alias)
    /// </summary>
    [McpServerTool, Description("Get products in a specific category with sorting and pagination. Alias for get_products_by_category with snake_case parameter names. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive).")]
    public async Task<string> GetProductsByCategorySnakeCase(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'.")] string category,
        [Description("Sort field: name, price, stock (default: name)")] string? sort_by = null,
        [Description("Sort order: asc, desc, ascending, descending (default: asc)")] string? sort_order = null,
        [Description("Number of items per page (default: 10, max: 100)")] int? limit = null,
        [Description("Page number for pagination (default: 1)")] int? page = null,
        CancellationToken cancellationToken = default)
    {
        return await GetProductsByCategory(
            categoryId: category,
            sortBy: sort_by ?? "name",
            sortOrder: sort_order ?? "asc",
            limit: limit ?? 10,
            page: page ?? 1,
            cancellationToken
        );
    }

    /// <summary>
    /// LLM-COMPATIBILITY OVERLOAD: List products with snake_case sort parameters and 'category' alias.
    /// Delegates to ListProducts with converted parameter names.
    /// </summary>
    [McpServerTool, Description("List products in the catalog with optional filtering by CATEGORY (exact match), PRICE (gte/lte) and STOCK QUANTITY (gte/lte), sorting, and pagination. Uses snake_case parameter names for sort options and 'category' alias for categoryId. COMPARISON OPERATORS: category uses EXACT MATCH (case-insensitive), minPrice uses GTE (>=), maxPrice uses LTE (<=), minStock uses GTE (>=), maxStock uses LTE (<=). All comparisons are INCLUSIVE (boundary values are included for price/stock).")]
    public async Task<string> ListProductsSnakeSort(
        [Description("Category ID for EXACT MATCH (case-insensitive, optional). Alias for 'categoryId' parameter. Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'. Example: category='electronics' returns only products where category_id is exactly 'electronics'. Combines with price/stock filters.")] string? category = null,
        [Description("Minimum price filter using GTE operator (price >= minPrice). Boundary values ARE INCLUDED. Example: minPrice=50 returns products with price >= $50 (includes $50). Use for 'products $50 and above', 'products from $50', 'minimum $50'.")] decimal? minPrice = null,
        [Description("Maximum price filter using LTE operator (price <= maxPrice). Boundary values ARE INCLUDED. Example: maxPrice=200 returns products with price <= $200 (includes $200). Use for 'products under $200' (includes $200), 'products up to $200', 'maximum $200'.")] decimal? maxPrice = null,
        [Description("Minimum stock filter using GTE operator (stock >= minStock). Boundary values ARE INCLUDED. Example: minStock=10 returns products with stock >= 10 (includes 10). Use for 'products with 10 or more in stock', 'stock 10+'.")] int? minStock = null,
        [Description("Maximum stock filter using LTE operator (stock <= maxStock). Boundary values ARE INCLUDED. Example: maxStock=20 returns products with stock <= 20 (includes 20). Use for 'low stock items (20 or less)', 'stock up to 20'.")] int? maxStock = null,
        [Description("Sort field: name, price, stock (default: name)")] string? sort_by = null,
        [Description("Sort order: asc, desc, ascending, descending (default: asc)")] string? sort_order = null,
        [Description("Number of items per page (default: 50, max: 100)")] int? limit = null,
        [Description("Page number for pagination (default: 1)")] int? page = null,
        CancellationToken cancellationToken = default)
    {
        return await ListProducts(
            categoryId: category ?? "",
            minPrice: minPrice ?? 0,
            maxPrice: maxPrice ?? 0,
            minStock: minStock ?? 0,
            maxStock: maxStock ?? 0,
            sortBy: sort_by ?? "name",
            sortOrder: sort_order ?? "asc",
            limit: limit ?? 50,
            page: page ?? 1,
            cancellationToken
        );
    }

    /// <summary>
    /// LLM-COMPATIBILITY OVERLOAD: Search products with snake_case sort parameters.
    /// Delegates to SearchProducts with converted parameter names.
    /// </summary>
    [McpServerTool, Description("Search products by name with sorting and pagination. Uses snake_case parameter names for sort options.")]
    public async Task<string> SearchProductsSnakeSort(
        [Description("Search query for product name (partial match)")] string query,
        [Description("Sort field: name, price, stock (default: name)")] string? sort_by = null,
        [Description("Sort order: asc, desc, ascending, descending (default: asc)")] string? sort_order = null,
        [Description("Number of items per page (default: 10, max: 100)")] int? limit = null,
        [Description("Page number for pagination (default: 1)")] int? page = null,
        CancellationToken cancellationToken = default)
    {
        return await SearchProducts(
            query: query,
            sortBy: sort_by ?? "name",
            sortOrder: sort_order ?? "asc",
            limit: limit ?? 10,
            page: page ?? 1,
            cancellationToken
        );
    }

    /// <summary>
    /// LLM-COMPATIBILITY OVERLOAD: Count products by category with 'category' parameter.
    /// Delegates to CountProductsInCategory with converted parameter names.
    /// </summary>
    [McpServerTool, Description("Count the number of products in a specific category. Accepts 'category' parameter name as alias for categoryId. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive).")]
    public async Task<string> CountProductsInCategoryAlias(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be counted. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'.")] string category,
        CancellationToken cancellationToken = default)
    {
        return await CountProductsInCategory(
            categoryId: category,
            cancellationToken
        );
    }

    /// <summary>
    /// LLM-COMPATIBILITY OVERLOAD: Get all products in category with 'category' parameter.
    /// Delegates to GetAllProductsInCategory with converted parameter names.
    /// </summary>
    [McpServerTool, Description("Get all products in a specific category without pagination. Accepts 'category' parameter name as alias for categoryId. COMPARISON OPERATOR: Uses EXACT MATCH (EQ) on category_id field (case-insensitive).")]
    public async Task<string> GetAllProductsInCategoryAlias(
        [Description("Category ID for EXACT MATCH (case-insensitive). Only products with category_id exactly matching this value will be returned. Must use lowercase: 'electronics', 'office', 'accessories', 'furniture', 'software'.")] string category,
        CancellationToken cancellationToken = default)
    {
        return await GetAllProductsInCategory(
            categoryId: category,
            cancellationToken
        );
    }

    /// <summary>
    /// Format helper for converting data to CSV or Markdown table format.
    /// </summary>
    public static class FormatHelper
    {
        /// <summary>
        /// Formats a list of product objects as CSV with header row.
        /// Uses reflection to dynamically extract properties.
        /// </summary>
        public static string FormatProductsAsCsv(List<object> products)
        {
            if (products.Count == 0)
            {
                return "id,name,description,price,stock,category_id\n(no products)";
            }

            var csv = new StringBuilder();

            // Extract properties from first object to determine headers
            var firstProduct = products[0];
            var properties = firstProduct.GetType().GetProperties();

            // Header row
            var headers = properties.Select(p => p.Name.ToLower()).ToArray();
            csv.AppendLine(string.Join(",", headers));

            // Data rows
            foreach (var product in products)
            {
                var values = properties.Select(p =>
                {
                    var value = p.GetValue(product);
                    if (value == null) return "";

                    // Handle special characters and formatting
                    var stringValue = value.ToString() ?? "";

                    // Escape quotes and wrap in quotes if contains comma, quote, or newline
                    if (stringValue.Contains(',') || stringValue.Contains('"') || stringValue.Contains('\n'))
                    {
                        stringValue = $"\"{stringValue.Replace("\"", "\"\"")}\"";
                    }

                    return stringValue;
                });

                csv.AppendLine(string.Join(",", values));
            }

            // Add summary row
            csv.AppendLine();
            csv.AppendLine($"TOTAL,{products.Count} products");

            return csv.ToString();
        }

        /// <summary>
        /// Formats a list of product objects as a Markdown table.
        /// More verbose but better for LLM analysis and calculations.
        /// </summary>
        public static string FormatProductsAsMarkdown(List<object> products)
        {
            if (products.Count == 0)
            {
                return "| No products found |\n|---|";
            }

            var md = new StringBuilder();

            // Extract properties from first object
            var firstProduct = products[0];
            var properties = firstProduct.GetType().GetProperties();

            // Header row
            var headers = properties.Select(p => p.Name).ToArray();
            md.AppendLine("| " + string.Join(" | ", headers) + " |");
            md.AppendLine("| " + string.Join("---", new string[headers.Length].Select(_ => "|")) + " |");

            // Data rows
            foreach (var product in products)
            {
                var values = properties.Select(p =>
                {
                    var value = p.GetValue(product);
                    return value?.ToString() ?? "";
                });

                md.AppendLine("| " + string.Join(" | ", values) + " |");
            }

            return md.ToString();
        }
    }
}
