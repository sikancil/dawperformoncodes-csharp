using System.Text.Json;
using websocket.AI;

namespace websocket.Tests;

/// <summary>
/// Simple test to verify multi-turn tool calling works correctly.
/// This tests Scenario 2: Complex Aggregation Analysis
/// </summary>
public class MultiTurnToolCallingTest
{
    /// <summary>
    /// Test query for Scenario 2: Complex Aggregation Analysis
    /// Expected behavior:
    /// - Turn 1: Call get_category_statistics tool
    /// - Turn 2: Analyze returned data and perform calculations
    /// </summary>
    public const string Scenario2Query = """
        Use category statistics to perform a comprehensive inventory analysis:

        1. Calculate the TOTAL stock value across ALL categories combined
        2. Find which category has the HIGHEST average price per product
        3. Determine which category has the LOWEST total stock
        4. Count how many categories have more than 1000 total stock
        5. Find the price range (difference between max and min) across all categories

        For each calculation, show your work and explain which mathematical operation you used (SUM, COUNT, AVG, MIN, MAX).
        """;

    /// <summary>
    /// Expected results for Scenario 2 (based on database)
    /// </summary>
    public class Scenario2ExpectedResults
    {
        public const int TotalStock = 9512; // Sum of all categories
        public const string HighestAvgCategory = "software"; // Likely has highest average price
        public const string LowestStockCategory = "furniture"; // 568 total stock
        public const int CategoriesOver1000 = 4; // accessories, software, electronics, office
    }

    /// <summary>
    /// Verify multi-turn execution pattern
    /// </summary>
    public static bool VerifyMultiTurnPattern(JsonDocument response)
    {
        // Check for TurnStart and TurnComplete events
        var events = response.RootElement.GetProperty("events");
        bool hasTurnStart = false;
        bool hasTurnComplete = false;
        int turnCount = 0;

        foreach (var eventElem in events.EnumerateArray())
        {
            var eventType = eventElem.GetProperty("type").GetString();
            if (eventType == "TurnStart")
            {
                hasTurnStart = true;
                turnCount++;
            }
            if (eventType == "TurnComplete")
            {
                hasTurnComplete = true;
            }
        }

        return hasTurnStart && hasTurnComplete && turnCount >= 1;
    }
}

/// <summary>
/// Multi-turn test scenarios for verification
/// </summary>
public static class MultiTurnTestScenarios
{
    /// <summary>
    /// Scenario 2: Complex Aggregation Analysis
    /// Expected: 1-2 turns, get_category_statistics tool, mathematical calculations
    /// </summary>
    public static readonly ScenarioInfo Scenario2 = new()
    {
        Name = "Complex Aggregation Analysis",
        Query = MultiTurnToolCallingTest.Scenario2Query,
        ExpectedTurns = 2,
        ExpectedTools = new[] { "get_category_statistics" },
        ExpectedResults = new Dictionary<string, object>
        {
            ["totalStock"] = MultiTurnToolCallingTest.Scenario2ExpectedResults.TotalStock,
            ["highestAvgCategory"] = MultiTurnToolCallingTest.Scenario2ExpectedResults.HighestAvgCategory,
            ["lowestStockCategory"] = MultiTurnToolCallingTest.Scenario2ExpectedResults.LowestStockCategory,
            ["categoriesOver1000"] = MultiTurnToolCallingTest.Scenario2ExpectedResults.CategoriesOver1000
        }
    };

    /// <summary>
    /// Scenario 4: Business Intelligence Operations
    /// Expected: 3-4 turns, category_statistics + get_products_by_category
    /// </summary>
    public static readonly ScenarioInfo Scenario4 = new()
    {
        Name = "Business Intelligence Operations",
        Query = """
            Act as a business intelligence analyst. I need you to:

            1. Find all products in the 'electronics' and 'office' categories that are LOW in stock (less than 50 units)
            2. For each low-stock item, calculate the potential revenue loss if we run out (price × current stock)
            3. Identify which category would benefit most from restocking based on total stock levels
            4. Recommend a prioritized restocking list showing which products to reorder first, sorted by:
               - Primary: Lowest stock (most urgent)
               - Secondary: Highest price (most revenue impact)

            Use category statistics to get totals, then drill down into specific products. Present this as a professional business report.
            """,
        ExpectedTurns = 4,
        ExpectedTools = new[] { "get_category_statistics", "get_products_by_category" }
    };
}

/// <summary>
/// Information about a test scenario
/// </summary>
public class ScenarioInfo
{
    public string Name { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public int ExpectedTurns { get; set; }
    public string[] ExpectedTools { get; set; } = Array.Empty<string>();
    public Dictionary<string, object> ExpectedResults { get; set; } = new();
}
