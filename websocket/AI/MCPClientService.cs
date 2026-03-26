using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace websocket.AI;

/// <summary>
/// MCP connection status for monitoring and UI display.
/// </summary>
public enum MCPStatus
{
    /// <summary>MCP is connecting or retrying</summary>
    Connecting,
    /// <summary>MCP is connected and ready</summary>
    Connected,
    /// <summary>MCP is disconnected (graceful degradation mode)</summary>
    Disconnected,
    /// <summary>MCP connection failed (will retry)</summary>
    Failed
}

/// <summary>
/// MCP health status for frontend display.
/// Similar to AIHealthStatus for consistency.
/// </summary>
public class MCPHealthStatus
{
    public bool IsHealthy { get; set; }
    public string ServerUrl { get; set; } = string.Empty;
    public string? Message { get; set; }
    public int ToolCount { get; set; }
    public MCPStatus Status { get; set; }
}

/// <summary>
/// Service for interacting with MCP servers (specifically the REST API's MCP endpoint).
/// Handles tool calls and responses with retry logic and graceful degradation.
/// </summary>
public class MCPClientService
{
    private readonly MCPOptions _options;
    private readonly ILogger<MCPClientService> _logger;
    private readonly HttpClient _httpClient;
    private string? _sessionId;

    // Connection state management
    private MCPStatus _status = MCPStatus.Connecting;
    private readonly object _lock = new();
    private int _retryCount = 0;

    /// <summary>
    /// Event raised when MCP connection status changes.
    /// Subscribers receive (newStatus, healthStatus) tuple.
    /// </summary>
    public event Action<MCPStatus, MCPHealthStatus>? StatusChanged;
    private const int MaxRetries = 5;
    private readonly TimeSpan[] _retryDelays = new[]
    {
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(30)
    };

    // Health status
    public MCPStatus Status => _status;
    public string? SessionId => _sessionId;
    public bool IsConnected => _status == MCPStatus.Connected;

    public MCPClientService(IOptions<MCPOptions> options, ILogger<MCPClientService> logger, IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient("MCP");
        _httpClient.BaseAddress = new Uri(_options.ServerUrl);

        _logger.LogInformation("MCP Client Service created - Server: {ServerUrl}", _options.ServerUrl);
    }

    /// <summary>
    /// Helper method to update status and notify subscribers.
    /// Thread-safe and ensures events are raised outside of lock context.
    /// </summary>
    private void SetStatus(MCPStatus newStatus)
    {
        MCPHealthStatus? healthStatus = null;

        lock (_lock)
        {
            _status = newStatus;

            // Build health status for event payload
            healthStatus = new MCPHealthStatus
            {
                IsHealthy = newStatus == MCPStatus.Connected,
                ServerUrl = _options.ServerUrl,
                Status = newStatus,
                ToolCount = 0, // Will be updated asynchronously if connected
                Message = newStatus switch
                {
                    MCPStatus.Connected => "MCP Server is connected and ready",
                    MCPStatus.Connecting => $"Connecting to MCP Server... (Attempt {_retryCount}/{MaxRetries})",
                    MCPStatus.Disconnected => "MCP Server is disconnected - AI operating in degraded mode",
                    MCPStatus.Failed => "MCP Server connection failed",
                    _ => "Unknown status"
                }
            };
        }

        // Notify subscribers outside of lock to prevent deadlocks
        StatusChanged?.Invoke(newStatus, healthStatus);

        _logger.LogDebug("MCP Client: Status changed to {Status} - {Message}", newStatus, healthStatus?.Message);
    }

    /// <summary>
    /// Initialize the MCP session with retry logic and graceful degradation.
    /// - Retries with exponential backoff if MCP server is not ready
    /// - Continues in disconnected mode if retries exhausted
    /// - Status can be checked via Status property
    /// IMPORTANT: Do NOT send Mcp-Session-Id header during initialize.
    /// The server will create a new session and return the session ID in response headers.
    /// </summary>
    public async Task InitializeAsync()
    {
        lock (_lock)
        {
            _retryCount = 0;
        }
        SetStatus(MCPStatus.Connecting);

        _logger.LogWarning(
            "🔄 MCP Client: Waiting for MCP Server at {ServerUrl} to be ready... " +
            "AI will function in degraded mode (without tools) until MCP connects.",
            _options.ServerUrl);

        bool connected = false;
        Exception? lastException = null;

        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            try
            {
                _logger.LogInformation(
                    "🔄 MCP Client: Connection attempt {Attempt}/{MaxAttempts} to {ServerUrl}...",
                    attempt + 1, MaxRetries, _options.ServerUrl);

                // Clear headers - DO NOT add Mcp-Session-Id for initialize request
                _httpClient.DefaultRequestHeaders.Clear();
                // MCP server requires both content types in Accept header
                _httpClient.DefaultRequestHeaders.Add("Accept", "application/json, text/event-stream");

                var initRequest = new
                {
                    jsonrpc = "2.0",
                    id = 1,
                    method = "initialize",
                    @params = new
                    {
                        protocolVersion = "2024-11-05",
                        capabilities = new { },
                        clientInfo = new
                        {
                            name = "WebSocketAI",
                            version = "1.0.0"
                        }
                    }
                };

                var response = await _httpClient.PostAsJsonAsync("", initRequest);
                response.EnsureSuccessStatusCode();

                // EXTRACT SESSION ID from response headers
                if (response.Headers.TryGetValues("Mcp-Session-Id", out var sessionIds))
                {
                    _sessionId = sessionIds.FirstOrDefault();
                    _logger.LogInformation("✅ MCP Client: Session established: {SessionId}", _sessionId);

                    // Add session ID to default headers for subsequent requests
                    _httpClient.DefaultRequestHeaders.Add("Mcp-Session-Id", _sessionId);
                }
                else
                {
                    _logger.LogWarning("⚠️ MCP Client: Server did not return a session ID");
                }

                var content = await response.Content.ReadAsStringAsync();

                // Parse SSE format: "event: message\ndata: {...}\n\n"
                var jsonData = ExtractSseData(content);
                _logger.LogDebug("MCP initialized: {Content}", jsonData);

                // Parse the initialize response to get session info if provided
                var jsonDoc = JsonDocument.Parse(jsonData);
                if (jsonDoc.RootElement.TryGetProperty("result", out var result))
                {
                    var serverName = result.GetProperty("serverInfo").GetProperty("name").GetString();
                    var serverVersion = result.GetProperty("serverInfo").GetProperty("version").GetString();
                    _logger.LogInformation("✅ MCP Client: Connected to {ServerName} v{ServerVersion}", serverName, serverVersion);
                }

                // Connection successful
                lock (_lock)
                {
                    _retryCount = 0;
                }
                SetStatus(MCPStatus.Connected);
                connected = true;
                break;
            }
            catch (HttpRequestException ex) when (attempt < MaxRetries - 1)
            {
                lastException = ex;
                _retryCount = attempt + 1;
                var delay = _retryDelays[Math.Min(attempt, _retryDelays.Length - 1)];

                _logger.LogWarning(
                    "⚠️ MCP Client: Connection attempt {Attempt}/{MaxAttempts} failed: {Error}. " +
                    "Retrying in {Delay}s... (Attempt {RetryCount}/{MaxRetries})",
                    attempt + 1, MaxRetries, ex.Message, delay.TotalSeconds, _retryCount, MaxRetries);

                SetStatus(MCPStatus.Connecting);

                await Task.Delay(delay);
            }
            catch (Exception ex) when (attempt < MaxRetries - 1)
            {
                lastException = ex;
                _retryCount = attempt + 1;
                var delay = _retryDelays[Math.Min(attempt, _retryDelays.Length - 1)];

                _logger.LogWarning(
                    "⚠️ MCP Client: Connection attempt {Attempt}/{MaxAttempts} failed: {Error}. " +
                    "Retrying in {Delay}s... (Attempt {RetryCount}/{MaxRetries})",
                    attempt + 1, MaxRetries, ex.Message, delay.TotalSeconds, _retryCount, MaxRetries);

                SetStatus(MCPStatus.Connecting);

                await Task.Delay(delay);
            }
            catch (Exception ex)
            {
                lastException = ex;
                break;
            }
        }

        if (!connected)
        {
            lock (_lock)
            {
                _retryCount = 0;
            }
            SetStatus(MCPStatus.Disconnected);

            _logger.LogError(
                "❌ MCP Client: Failed to connect after {MaxAttempts} attempts. " +
                "AI will function in degraded mode (without tools). Error: {Error}",
                MaxRetries, lastException?.Message ?? "Unknown error");

            _logger.LogWarning(
                "💡 MCP Client: The AI service will continue to operate, but without access to MCP tools. " +
                "This is expected behavior when the MCP Server (REST API) is not available. " +
                "Users can still chat with the AI, but tool-enhanced queries will not work.");
        }
    }

    /// <summary>
    /// Extract JSON data from SSE format (event: message\ndata: {...}\n\n)
    /// </summary>
    private static string ExtractSseData(string sseContent)
    {
        // SSE format: "event: message\ndata: {...}\n\n"
        // We need to extract just the JSON data part
        if (string.IsNullOrWhiteSpace(sseContent))
            return sseContent;

        var lines = sseContent.Split('\n');
        foreach (var line in lines)
        {
            if (line.StartsWith("data: "))
            {
                return line[6..]; // Remove "data: " prefix
            }
        }

        // If no data line found, return original
        return sseContent;
    }

    /// <summary>
    /// List available tools from the MCP server.
    /// Returns empty list if MCP is disconnected (graceful degradation).
    /// </summary>
    public async Task<List<McpTool>> ListToolsAsync(CancellationToken cancellationToken = default)
    {
        // Check if MCP is connected - return empty list if disconnected (graceful degradation)
        if (!IsConnected)
        {
            _logger.LogDebug("MCP Client: Not connected, returning empty tool list (degraded mode)");
            return new List<McpTool>();
        }

        try
        {
            EnsureSessionId();

            var request = new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "tools/list"
            };

            var response = await _httpClient.PostAsJsonAsync("", request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            // Extract JSON from SSE format
            var jsonData = ExtractSseData(content);
            _logger.LogDebug("MCP tools/list response: {Content}", jsonData);

            var jsonDoc = JsonDocument.Parse(jsonData);
            if (jsonDoc.RootElement.TryGetProperty("result", out var result))
            {
                var tools = new List<McpTool>();
                foreach (var tool in result.GetProperty("tools").EnumerateArray())
                {
                    // Parse inputSchema if present, otherwise null
                    JsonNode? inputSchema = null;
                    if (tool.TryGetProperty("inputSchema", out var inputSchemaProp))
                    {
                        inputSchema = JsonNode.Parse(inputSchemaProp.GetRawText());
                    }

                    var mcpTool = new McpTool
                    {
                        Name = tool.GetProperty("name").GetString() ?? string.Empty,
                        Description = tool.TryGetProperty("description", out var desc)
                            ? desc.GetString() ?? string.Empty
                            : string.Empty,
                        InputSchema = inputSchema
                    };

                    tools.Add(mcpTool);
                }
                return tools;
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "MCP Client: HTTP error while listing tools - entering disconnected mode");
            lock (_lock)
            {
                _sessionId = null;
            }
            SetStatus(MCPStatus.Disconnected);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list MCP tools");
        }

        return new List<McpTool>();
    }

    /// <summary>
    /// Call a specific MCP tool with parameters.
    /// Returns error message if MCP is disconnected (graceful degradation).
    /// </summary>
    public async Task<string?> CallToolAsync(string toolName, Dictionary<string, object> arguments, CancellationToken cancellationToken = default)
    {
        // Check if MCP is connected before attempting tool call
        if (!IsConnected)
        {
            _logger.LogWarning("MCP Client: Not connected, cannot call tool {ToolName} (degraded mode)", toolName);
            return $"Error: MCP Server not connected. Tool '{toolName}' is not available in degraded mode.";
        }

        try
        {
            EnsureSessionId();

            var request = new
            {
                jsonrpc = "2.0",
                id = Guid.NewGuid().ToString(),
                method = "tools/call",
                @params = new
                {
                    name = toolName,
                    arguments = arguments
                }
            };

            _logger.LogInformation("Calling MCP tool: {ToolName} with arguments: {Arguments}", toolName, JsonSerializer.Serialize(arguments));

            var response = await _httpClient.PostAsJsonAsync("", request, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            // Extract JSON from SSE format
            var jsonData = ExtractSseData(content);
            _logger.LogDebug("MCP tool/{ToolName} response: {Content}", toolName, jsonData);

            var jsonDoc = JsonDocument.Parse(jsonData);
            if (jsonDoc.RootElement.TryGetProperty("result", out var result))
            {
                return result.GetProperty("content")[0].GetProperty("text").GetString();
            }
            else if (jsonDoc.RootElement.TryGetProperty("error", out var error))
            {
                _logger.LogError("MCP tool error: {Error}", error);
                return $"Error: {error.GetProperty("message").GetString()}";
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "MCP Client: HTTP error while calling tool {ToolName} - entering disconnected mode", toolName);
            lock (_lock)
            {
                _sessionId = null;
            }
            SetStatus(MCPStatus.Disconnected);
            return $"Error: Connection to MCP Server lost while calling tool '{toolName}'. Service is now in degraded mode.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to call MCP tool: {ToolName}", toolName);
            return $"Exception: {ex.Message}";
        }

        return null;
    }

    private void EnsureSessionId()
    {
        if (_sessionId == null)
        {
            throw new InvalidOperationException("MCP session not initialized. Call InitializeAsync() first.");
        }

        // Ensure the session ID header is present (in case headers were cleared)
        if (!_httpClient.DefaultRequestHeaders.Contains("Mcp-Session-Id"))
        {
            _httpClient.DefaultRequestHeaders.Add("Mcp-Session-Id", _sessionId);
        }

        // Ensure Accept header is present
        if (!_httpClient.DefaultRequestHeaders.Contains("Accept"))
        {
            _httpClient.DefaultRequestHeaders.Add("Accept", "application/json, text/event-stream");
        }
    }

    /// <summary>
    /// Check health status of the MCP server connection.
    /// - Returns current connection status (Connected/Connecting/Disconnected)
    /// - Tool count (0 if disconnected)
    /// - Similar pattern to AI health checking for consistency
    /// </summary>
    public async Task<MCPHealthStatus> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        // Return current status without making a request (avoids blocking)
        var healthStatus = new MCPHealthStatus
        {
            IsHealthy = IsConnected,
            ServerUrl = _options.ServerUrl,
            Status = _status,
            ToolCount = IsConnected ? (await GetToolCountAsync(cancellationToken)).GetValueOrDefault(0) : 0
        };

        if (IsConnected)
        {
            healthStatus.Message = "MCP Server is connected and ready";
        }
        else if (_status == MCPStatus.Connecting)
        {
            healthStatus.Message = $"Connecting to MCP Server... (Attempt {_retryCount}/{MaxRetries})";
        }
        else
        {
            healthStatus.Message = "MCP Server is disconnected - AI operating in degraded mode without tools";
        }

        return healthStatus;
    }

    /// <summary>
    /// Get the current tool count without making a full list request.
    /// Returns null if disconnected.
    /// </summary>
    private async Task<int?> GetToolCountAsync(CancellationToken cancellationToken = default)
    {
        if (!IsConnected)
        {
            return null;
        }

        try
        {
            var tools = await ListToolsAsync(cancellationToken);
            return tools.Count;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Attempt to reconnect to MCP server.
    /// Can be called to retry connection after a previous failure.
    /// </summary>
    public async Task<bool> TryReconnectAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
        {
            _logger.LogDebug("MCP Client: Already connected, no need to reconnect");
            return true;
        }

        _logger.LogInformation("MCP Client: Attempting to reconnect...");
        await InitializeAsync();
        return IsConnected;
    }
}

/// <summary>
/// Represents an MCP tool with schema for LLM function calling.
/// </summary>
public record McpTool
{
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    /// <summary>
    /// Input schema for the tool (JSON Schema format).
    /// Used to describe parameters to LLM for function calling.
    /// </summary>
    public JsonNode? InputSchema { get; init; }
}
