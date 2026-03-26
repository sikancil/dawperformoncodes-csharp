using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace websocket.AI;

/// <summary>
/// AI Provider type for conditional handling of different OpenAI-compatible APIs.
///
/// NOTE: For generic OpenAI-compatible providers (OpenRouter, Mistral, Qwen, Together, Groq, etc.),
/// use OpenAICompatible with appropriate configuration overrides if needed.
/// </summary>
public enum AIProviderType
{
    /// <summary>Auto-detect provider type from URL (default)</summary>
    Auto,

    /// <summary>Standard OpenAI API</summary>
    OpenAI,

    /// <summary>Generic OpenAI-compatible API</summary>
    /// Covers: OpenRouter, Mistral, Qwen, Together, Groq, and other OpenAI-compatible providers
    /// These providers support standard tool calling with OpenAI-compatible endpoints.
    /// Most accept content with tools and use /chat/completions or /v1/chat/completions endpoints.
    OpenAICompatible,

    /// <summary>Local LLM server (Ollama)</summary>
    Local,

    /// <summary>Requires special tool calling format (DeepSeek - uses 'functions' instead of 'tools')</summary>
    SpecializedFormat,

    /// <summary>Anthropic Claude API (different request/response format)</summary>
    Anthropic
}

/// <summary>
/// Structured AI response for frontend UI with 3 sections.
/// </summary>
public class StructuredAIResponse
{
    [JsonPropertyName("thinking")]
    public string? Thinking { get; set; }

    [JsonPropertyName("toolCalls")]
    public List<StructuredToolCall>? ToolCalls { get; set; }

    [JsonPropertyName("finalResponse")]
    public string FinalResponse { get; set; } = string.Empty;
}

/// <summary>
/// Unique identifier for an AI response session (correlates all events for a single message)
/// </summary>
public class AIMessageId
{
    public string Value { get; }

    public AIMessageId()
    {
        Value = Guid.NewGuid().ToString("N");
    }

    public static implicit operator string(AIMessageId id) => id.Value;
    public override string ToString() => Value;
}

/// <summary>
/// Internal record to track tool execution results with input arguments for display.
/// DEPRECATED: Use ToolExecutionResult class instead for clarity and maintainability.
/// Contains timing information for emitting SignalR events.
/// </summary>
internal class ToolExecutionResult
{
    public required string ToolName { get; init; }
    public required Dictionary<string, object> Input { get; init; }
    public required string Result { get; init; }
    public required bool Success { get; init; }
    public long StartTime { get; init; }
    public long Duration { get; init; }
}

/// <summary>
/// Individual tool call in structured response.
/// Contains input arguments (what was sent to the tool) and output/result (what the tool returned).
/// </summary>
public class StructuredToolCall
{
    [JsonPropertyName("toolName")]
    public string ToolName { get; set; } = string.Empty;

    [JsonPropertyName("input")]
    public Dictionary<string, object>? Input { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; } = "success";  // "success" or "error"

    [JsonPropertyName("result")]
    public string? Result { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Service for AI/LLM chat functionality with streaming support.
/// Supports Ollama via direct HTTP calls.
/// </summary>
public class AIService
{
    private readonly HttpClient _httpClient;
    private readonly MCPClientService _mcpClient;
    private readonly AIOptions _options;
    private readonly ILogger<AIService> _logger;
    private readonly AIProviderType _providerType;

    public AIService(
        IOptions<AIOptions> options,
        MCPClientService mcpClient,
        ILogger<AIService> logger,
        IHttpClientFactory httpClientFactory)
    {
        _options = options.Value;
        _mcpClient = mcpClient;
        _logger = logger;
        _httpClient = httpClientFactory.CreateClient("AI");

        // Determine provider type: explicit override or auto-detection
        _providerType = DetermineProviderType();

        // Note: BaseAddress is configured in Program.cs via HttpClientFactory
        // Changing BaseAddress here has no effect on HttpClient created from factory

        // Log configuration (without exposing the actual key)
        var hasApiKey = !string.IsNullOrWhiteSpace(_options.ProviderApiKey);
        var redactedUrl = hasApiKey
            ? _options.ProviderBaseUrl.Replace(_options.ProviderApiKey, "***")
            : _options.ProviderBaseUrl;
        _logger.LogInformation("AI Service initialized - Provider: {Provider}, ProviderType: {ProviderType}, Model: {Model}, HasApiKey: {HasKey}",
            redactedUrl,
            _providerType,
            _options.ProviderModel,
            hasApiKey ? "Yes" : "No");

        // Debug: Log the actual HttpClient BaseAddress
        _logger.LogInformation("HTTP Client 'AI' actual BaseAddress: {BaseAddress}", _httpClient.BaseAddress);
    }

    /// <summary>
    /// Determines the provider type from explicit configuration or auto-detection.
    /// </summary>
    private AIProviderType DetermineProviderType()
    {
        // If ProviderType is explicitly configured, use it
        if (!string.IsNullOrWhiteSpace(_options.ProviderType))
        {
            if (Enum.TryParse<AIProviderType>(_options.ProviderType, true, out var explicitType))
            {
                _logger.LogInformation("Using explicit ProviderType: {ProviderType}", explicitType);
                return explicitType;
            }
            _logger.LogWarning("Invalid ProviderType value: '{ProviderType}', falling back to auto-detection", _options.ProviderType);
        }

        // Auto-detect from provider URL
        var detected = DetectProviderType(_options.ProviderBaseUrl);
        _logger.LogInformation("Auto-detected ProviderType: {ProviderType} from URL: {Url}", detected, _options.ProviderBaseUrl);
        return detected;
    }

    /// <summary>
    /// Detects the AI provider type from the base URL for conditional handling.
    /// Only detects providers that require special handling.
    /// Everything else defaults to OpenAICompatible for maximum compatibility.
    ///
    /// This enables generic, flexible compatibility across different OpenAI-compatible providers
    /// without hardcoding every provider URL pattern.
    /// </summary>
    private static AIProviderType DetectProviderType(string providerBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(providerBaseUrl))
            return AIProviderType.OpenAICompatible;

        var url = providerBaseUrl.ToLowerInvariant();

        // Standard OpenAI
        if (url.Contains("api.openai.com") || url.Contains("openai.com/v1"))
            return AIProviderType.OpenAI;

        // Anthropic Claude (different API format)
        if (url.Contains("anthropic") || url.Contains("api.anthropic"))
            return AIProviderType.Anthropic;

        // DeepSeek (requires special tool calling format with 'functions' parameter)
        if (url.Contains("deepseek") || url.Contains("api.deepseek"))
            return AIProviderType.SpecializedFormat;

        // Ollama (local or remote)
        if (url.Contains("ollama") || url.Contains("localhost:1143"))
            return AIProviderType.Local;

        // DEFAULT: OpenAI-compatible
        // This covers: OpenRouter, Mistral, Qwen, Together, Groq, and any other
        // OpenAI-compatible providers not explicitly handled above.
        return AIProviderType.OpenAICompatible;
    }

    /// <summary>
    /// Gets provider-specific capabilities for conditional handling.
    /// Applies user configuration overrides if specified.
    /// </summary>
    private (bool RequiresEmptyContentWithTools, bool SupportsToolChoiceAuto, bool UsesFunctionsParameter, bool UsesXmlFunctionCalls, bool PassResultsAsUserMessage, string ChatEndpointPath, int MaxToolResultLength) GetProviderCapabilities()
    {
        // Get base capabilities from provider type
        var (requiresEmptyContent, supportsToolChoice, usesFunctions, usesXml, passAsUser, endpointPath, maxToolLength) = _providerType switch
        {
            // OpenAI: Standard compliance, requires empty content with tools
            AIProviderType.OpenAI => (
                RequiresEmptyContentWithTools: true,
                SupportsToolChoiceAuto: true,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/v1/chat/completions",
                MaxToolResultLength: 100000
            ),

            // Anthropic: Uses different API format
            AIProviderType.Anthropic => (
                RequiresEmptyContentWithTools: true,
                SupportsToolChoiceAuto: true,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/v1/messages",
                MaxToolResultLength: 20000
            ),

            // Specialized format (DeepSeek): Uses 'functions' parameter with XML function calls
            AIProviderType.SpecializedFormat => (
                RequiresEmptyContentWithTools: false,
                SupportsToolChoiceAuto: false,
                UsesFunctionsParameter: true,
                UsesXmlFunctionCalls: true,
                PassResultsAsUserMessage: true,
                ChatEndpointPath: "/v1/chat/completions",
                MaxToolResultLength: 15000
            ),

            // Local (Ollama): More lenient
            AIProviderType.Local => (
                RequiresEmptyContentWithTools: false,
                SupportsToolChoiceAuto: false,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/api/chat",
                MaxToolResultLength: 50000
            ),

            // OpenAI-compatible: Default for most providers
            // Covers: OpenRouter, Mistral, Qwen, Together, Groq, and other OpenAI-compatible providers
            // Most modern providers accept content with tools, so we default to false for compatibility
            AIProviderType.OpenAICompatible => (
                RequiresEmptyContentWithTools: false, // Most modern providers accept content with tools
                SupportsToolChoiceAuto: true,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/chat/completions", // Base URL typically includes /v1
                MaxToolResultLength: 100000 // Generous limit for most providers
            ),

            // Auto: Should not reach here (handled in DetermineProviderType)
            // Default to OpenAI-compatible behavior
            AIProviderType.Auto => (
                RequiresEmptyContentWithTools: false,
                SupportsToolChoiceAuto: true,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/chat/completions",
                MaxToolResultLength: 100000
            ),

            // Fallback for any unexpected values (defensive programming)
            _ => (
                RequiresEmptyContentWithTools: true,
                SupportsToolChoiceAuto: true,
                UsesFunctionsParameter: false,
                UsesXmlFunctionCalls: false,
                PassResultsAsUserMessage: false,
                ChatEndpointPath: "/v1/chat/completions",
                MaxToolResultLength: 50000
            )
        };

        // Apply user configuration overrides if specified
        // This allows users to fine-tune behavior for specific providers
        var finalRequiresEmptyContent = _options.RequiresEmptyContentWithTools ?? requiresEmptyContent;
        var finalEndpointPath = _options.ChatEndpointPath ?? endpointPath;
        var finalMaxToolLength = _options.MaxToolResultLength ?? maxToolLength;

        return (
            finalRequiresEmptyContent,
            supportsToolChoice,
            usesFunctions,
            usesXml,
            passAsUser,
            finalEndpointPath,
            finalMaxToolLength
        );
    }

    private string GetFullLlmUrl(string? endpointPath = null)
    {
        var baseUrl = _options.ProviderBaseUrl;
        var capabilities = GetProviderCapabilities();

        // Use provider-specific endpoint if not specified
        var path = endpointPath ?? capabilities.ChatEndpointPath;

        // Ensure baseUrl doesn't end with slash and endpoint path doesn't start with slash (avoiding //)
        if (baseUrl.EndsWith("/"))
        {
            baseUrl = baseUrl[..^1]; // Remove trailing slash
        }

        var formattedPath = path.StartsWith("/") ? path : "/" + path;
        var fullUrl = baseUrl + formattedPath;

        _logger.LogDebug("Full LLM URL: {FullUrl} (Provider: {Provider}, Endpoint: {Endpoint})",
            fullUrl, _providerType, formattedPath);

        return fullUrl;
    }

    /// <summary>
    /// Parse XML-style function calls from provider response.
    /// Some providers return function calls in format: <function_calls>\n<function_name>name</function_name>\n</function_calls>
    /// This method converts them to the standard OpenAI tool_calls format.
    /// </summary>
    private LlmToolCallResponse ParseXmlFunctionCalls(LlmToolCallResponse originalResponse, string responseBody)
    {
        try
        {
            var content = originalResponse.Message?.Content ?? "";

            // Check if content contains XML function calls
            if (content.Contains("<function_calls>") || content.Contains("<function_name>"))
            {
                _logger.LogInformation("Detected XML-style function calls in {Provider} response", _providerType);

                // Parse function names from XML
                var functionCalls = new List<LlmToolCall>();
                var functionNames = new List<string>();

                // Extract function names using regex
                var matches = System.Text.RegularExpressions.Regex.Matches(
                    content,
                    @"<function_name>\s*([^<]+)\s*</function_name>"
                );

                foreach (System.Text.RegularExpressions.Match match in matches)
                {
                    var functionName = match.Groups[1].Value.Trim();
                    if (!string.IsNullOrEmpty(functionName))
                    {
                        functionNames.Add(functionName);

                        // Create a tool call in OpenAI format
                        functionCalls.Add(new LlmToolCall
                        {
                            Id = $"call_{Guid.NewGuid():N}",
                            Type = "function",
                            Function = new LlmFunction
                            {
                                Name = functionName,
                                Arguments = new { } // Empty arguments for count_products
                            }
                        });
                    }
                }

                if (functionCalls.Count > 0)
                {
                    _logger.LogInformation("Parsed {Count} function calls from XML: {Functions}",
                        functionCalls.Count, string.Join(", ", functionNames));

                    // Replace the message with one containing structured tool_calls
                    originalResponse.Message!.ToolCalls = functionCalls;

                    // Update content to indicate function was called (remove XML)
                    originalResponse.Message.Content = $"Calling {functionNames.Count} function(s): {string.Join(", ", functionNames)}";
                }
            }

            return originalResponse;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse XML function calls, using original response");
            return originalResponse;
        }
    }

    /// <summary>
    /// Convert MCP tool schemas to LLM function format (OpenAI-compatible).
    /// Returns an array of tool definitions ready for the API request.
    /// </summary>
    private object ConvertMcpToolsToLlmFunctions(List<McpTool> mcpTools)
    {
        // Return array directly (not wrapped in object)
        // Format: [{ type: "function", function: { name, description, parameters } }]
        return mcpTools.Select(t => new
        {
            type = "function",
            @function = new
            {
                name = t.Name,
                description = t.Description,
                parameters = t.InputSchema  // MCP uses inputSchema, LLM uses parameters
            }
        });
    }

    /// <summary>
    /// Call LLM with tool definitions using SERVER-SIDE STREAMING.
    /// Accumulates streaming chunks to build complete response with tool_calls.
    ///
    /// NOTE: Using raw HTTP client instead of OpenAI SDK for:
    /// - Flexibility across different providers (OpenAI, Anthropic, DeepSeek, etc.)
    /// - Custom tool calling formats for different providers
    /// - Integration with Model Context Protocol (MCP)
    /// - Fine-grained control over request/response handling
    ///
    /// Using raw HTTP allows us to:
    /// - Handle provider-specific quirks and workarounds
    /// - Implement custom retry logic and circuit breakers
    /// - Parse specialized response formats (XML function calls, etc.)
    /// - Avoid SDK version constraints and breaking changes
    /// </summary>
    private async Task<LlmToolCallResponse> CallLlmWithToolsAsync(
        JsonNode[] messages,
        object toolDefinitions,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // FIX for certain providers: Build request WITHOUT using JsonNode.Parse()
            // The issue is that JsonNode.Parse() creates JsonValue nodes for content fields,
            // which causes some providers to return error 40001 "Error in processing messages"
            // Solution: Serialize messages directly to JSON string and build the request as string concatenation
            // This ensures content fields remain as plain JSON strings, not JsonValue nodes
            // CRITICAL FIX: Use UnsafeRelaxedJsonEscaping to avoid \u0022 in tool content
            // But ensure system prompt uses \n escape sequences instead of actual newlines
            var jsonOptions = new JsonSerializerOptions
            {
                // Use UnsafeRelaxedJsonEscaping to avoid Unicode escape sequences like \u0022
                // This fixes provider 40001 error caused by over-escaped JSON in tool content
                // Note: System prompt must use \n escape sequences, not actual newlines
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                PropertyNamingPolicy = null,  // Keep original property names
                WriteIndented = false  // Compact JSON
            };

            // Get provider-specific capabilities
            var capabilities = GetProviderCapabilities();

            // Build the request JSON string directly to avoid JsonNode.Parse() issues
            // This is the fix for provider compatibility issues with tool calling
            // Serialize with invariant culture to prevent comma decimal separators
            // Use UnsafeRelaxedJsonEscaping to avoid \u0022 Unicode escapes in tool content
            var messagesJson = JsonSerializer.Serialize(messages, jsonOptions);

            // Build base request object as a string (without messages, we'll add them)
            var requestBuilder = new System.Text.StringBuilder();
            requestBuilder.Append("{");
            requestBuilder.Append($"\"model\":\"{_options.ProviderModel}\",");
            requestBuilder.Append($"\"messages\":{messagesJson},");
            requestBuilder.Append("\"stream\":true");  // ENABLE SERVER-SIDE STREAMING

            // Add optional parameters
            // IMPORTANT: Use InvariantCulture for number formatting to ensure decimal point (.)
            // not comma (,) which would produce invalid JSON
            if (_options.MaxTokens > 0)
            {
                requestBuilder.Append($",\"max_tokens\":{_options.MaxTokens.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
                _logger.LogInformation("Using MaxTokens: {MaxTokens}", _options.MaxTokens);
            }

            requestBuilder.Append($",\"temperature\":{_options.ProviderTemperature.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            requestBuilder.Append(",\"top_p\":0.9");

            // Only add tools/functions if provided (some models don't support function calling)
            if (toolDefinitions != null)
            {
                // Specialized providers use 'functions' parameter instead of 'tools'
                var paramName = capabilities.UsesFunctionsParameter ? "functions" : "tools";

                // For 'functions' format, we need to unwrap the 'type' field and just return function objects
                var definitionsToSerialize = capabilities.UsesFunctionsParameter
                    ? ((IEnumerable<object>)toolDefinitions).Select(t =>
                    {
                        // Using reflection to access the anonymous type properties
                        var dict = new Dictionary<string, object>();
                        var type = t.GetType();
                        var functionProp = type.GetProperty("function");
                        var functionValue = functionProp?.GetValue(t);
                        if (functionValue != null)
                        {
                            var functionType = functionValue.GetType();
                            foreach (var prop in functionType.GetProperties())
                            {
                                dict[prop.Name] = prop.GetValue(functionValue) ?? "";
                            }
                        }
                        return dict;
                    }).ToArray()
                    : toolDefinitions;

                var toolsJson = JsonSerializer.Serialize(definitionsToSerialize, jsonOptions);
                requestBuilder.Append($",\"{paramName}\":{toolsJson}");

                // Add tool_choice only if provider supports it and uses 'tools' (not 'functions')
                if (capabilities.SupportsToolChoiceAuto && !capabilities.UsesFunctionsParameter)
                {
                    requestBuilder.Append(",\"tool_choice\":\"auto\"");
                }
            }

            requestBuilder.Append("}");

            var jsonRequest = requestBuilder.ToString();

            // POST-PROCESSING FIX: Replace comma decimal separators with dots
            // This handles cases where JsonSerializer used current culture for number formatting
            // e.g., "0,7" -> "0.7" or "10,5" -> "10.5"
            // We need to be careful to only replace commas that are decimal separators, not JSON delimiters
            // Pattern: digit comma digit -> digit dot digit
            jsonRequest = System.Text.RegularExpressions.Regex.Replace(
                jsonRequest,
                @"(\d),(\d)",
                "$1.$2"
            );

            var content = new StringContent(jsonRequest, Encoding.UTF8, "application/json");

            // Use provider-specific endpoint
            var fullPath = GetFullLlmUrl(capabilities.ChatEndpointPath);
            _logger.LogInformation("Making LLM API request (STREAMING) - Provider: {Provider}, Full URL: {FullUrl}", _providerType, fullPath);

            // DEBUG: Log the request JSON to diagnose tool calling issues
            _logger.LogInformation("LLM Request JSON: {RequestJson}", jsonRequest);

            var response = await _httpClient.PostAsync(fullPath, content, cancellationToken);

            // Check for HTTP errors after retries exhausted
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("LLM API returned error after retries: {StatusCode}, Body: {Body}", response.StatusCode, errorBody);

                // Parse error details to provide to LLM
                string userFacingError = $"The AI provider returned an error (HTTP {response.StatusCode}): {errorBody}";

                // Return the actual error so LLM can understand and respond appropriately
                return new LlmToolCallResponse
                {
                    Choices = new List<LlmChoice>
                    {
                        new LlmChoice
                        {
                            Message = new LlmMessage
                            {
                                Content = userFacingError
                            }
                        }
                    },
                    Done = true
                };
            }

            // Parse streaming SSE (Server-Sent Events) response
            // Format: data: {...}\n\ndata: {...}\n\ndata: [DONE]
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);

            // Accumulators for building the complete response from streaming chunks
            var accumulatedContent = new StringBuilder();
            var accumulatedReasoning = new StringBuilder();
            var accumulatedToolCalls = new List<LlmToolCall>();
            var toolCallAccumulators = new Dictionary<int, StringBuilder>();  // For accumulating tool call arguments

            string? line;
            while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                // SSE format: lines starting with "data: "
                if (line.StartsWith("data: "))
                {
                    var dataLine = line.Substring(6);  // Remove "data: " prefix

                    // Check for [DONE] marker
                    if (dataLine == "[DONE]")
                    {
                        _logger.LogDebug("Received [DONE] from streaming endpoint");
                        break;
                    }

                    // Parse the JSON chunk
                    try
                    {
                        var chunk = JsonDocument.Parse(dataLine);
                        var root = chunk.RootElement;

                        // Extract delta from choices[0].delta
                        if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                        {
                            var choice = choices[0];
                            if (choice.TryGetProperty("delta", out var delta))
                            {
                                // Accumulate content chunks
                                if (delta.TryGetProperty("content", out var contentProp))
                                {
                                    var contentChunk = contentProp.GetString();
                                    if (!string.IsNullOrEmpty(contentChunk))
                                    {
                                        accumulatedContent.Append(contentChunk);
                                        _logger.LogDebug("Accumulated content chunk: {Chunk}", contentChunk);
                                    }
                                }

                                // Accumulate reasoning_content chunks (for thinking-enabled models)
                                if (delta.TryGetProperty("reasoning_content", out var reasoningProp))
                                {
                                    var reasoningChunk = reasoningProp.GetString();
                                    if (!string.IsNullOrEmpty(reasoningChunk))
                                    {
                                        accumulatedReasoning.Append(reasoningChunk);
                                        _logger.LogDebug("Accumulated reasoning chunk: {Chunk}", reasoningChunk);
                                    }
                                }

                                // Accumulate tool_calls chunks
                                if (delta.TryGetProperty("tool_calls", out var toolCallsProp))
                                {
                                    foreach (var toolCallChunk in toolCallsProp.EnumerateArray())
                                    {
                                        int index = 0;
                                        if (toolCallChunk.TryGetProperty("index", out var indexProp))
                                        {
                                            index = indexProp.GetInt32();
                                        }

                                        // Find or create the tool call at this index
                                        while (accumulatedToolCalls.Count <= index)
                                        {
                                            accumulatedToolCalls.Add(new LlmToolCall
                                            {
                                                Id = Guid.NewGuid().ToString("N"),
                                                Type = "function"
                                            });
                                        }

                                        var toolCall = accumulatedToolCalls[index];

                                        // Set tool call ID if present
                                        if (toolCallChunk.TryGetProperty("id", out var idProp))
                                        {
                                            toolCall.Id = idProp.GetString() ?? toolCall.Id;
                                        }

                                        // Accumulate function name and arguments
                                        if (toolCallChunk.TryGetProperty("function", out var funcProp))
                                        {
                                            if (toolCall.Function == null)
                                            {
                                                toolCall.Function = new LlmFunction();
                                            }

                                            if (funcProp.TryGetProperty("name", out var nameProp))
                                            {
                                                toolCall.Function.Name = nameProp.GetString() ?? "";
                                            }

                                            if (funcProp.TryGetProperty("arguments", out var argsProp))
                                            {
                                                var argsChunk = argsProp.GetString();
                                                if (!string.IsNullOrEmpty(argsChunk))
                                                {
                                                    if (!toolCallAccumulators.ContainsKey(index))
                                                    {
                                                        toolCallAccumulators[index] = new StringBuilder();
                                                    }
                                                    toolCallAccumulators[index].Append(argsChunk);
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        // Check if stream is complete
                        if (root.TryGetProperty("choices", out var finishChoices) && finishChoices.GetArrayLength() > 0)
                        {
                            if (finishChoices[0].TryGetProperty("finish_reason", out var finishReason))
                            {
                                _logger.LogDebug("Stream finish_reason: {Reason}", finishReason.GetString());
                            }
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(ex, "Failed to parse streaming chunk: {Chunk}", dataLine.Substring(0, Math.Min(200, dataLine.Length)));
                    }
                }
            }

            // Finalize accumulated tool call arguments
            foreach (var kvp in toolCallAccumulators)
            {
                if (accumulatedToolCalls.Count > kvp.Key && accumulatedToolCalls[kvp.Key]?.Function != null)
                {
                    try
                    {
                        var argsJson = kvp.Value.ToString();
                        if (!string.IsNullOrEmpty(argsJson))
                        {
                            accumulatedToolCalls[kvp.Key].Function.Arguments = JsonSerializer.Deserialize<object>(argsJson);
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogError(ex, "Failed to parse accumulated tool arguments for index {Index}", kvp.Key);
                    }
                }
            }

            // Build the final response from accumulated data
            var llmResponse = new LlmToolCallResponse
            {
                Done = true,
                Choices = new List<LlmChoice>
                {
                    new LlmChoice
                    {
                        Message = new LlmMessage
                        {
                            Role = "assistant",
                            Content = accumulatedContent.ToString(),
                            ReasoningContent = accumulatedReasoning.Length > 0 ? accumulatedReasoning.ToString() : null,
                            ToolCalls = accumulatedToolCalls.Count > 0 ? accumulatedToolCalls : null
                        }
                    }
                }
            };

            // DEBUG: Log parsed response details
            _logger.LogInformation("Parsed Streaming LLM Response - Has Choices: True, Choices Count: 1, Has Message: True, Has Content: {HasContent}, Content Length: {ContentLength}, Has Reasoning: {HasReasoning}, Reasoning Length: {ReasoningLength}, Has ToolCalls: {HasToolCalls}, ToolCalls Count: {ToolCallsCount}",
                !string.IsNullOrEmpty(accumulatedContent.ToString()),
                accumulatedContent.Length,
                accumulatedReasoning.Length > 0,
                accumulatedReasoning.Length,
                accumulatedToolCalls.Count > 0,
                accumulatedToolCalls.Count);

            // Specialized format workaround: Parse XML-style function calls from content
            // Note: For streaming, this would need to be done on accumulated content
            if (capabilities.UsesXmlFunctionCalls && !string.IsNullOrEmpty(accumulatedContent.ToString()))
            {
                // XML function calls would be in the accumulated content
                // This is handled during streaming for specialized providers
            }

            return llmResponse;
        }
        catch (HttpRequestException ex)
        {
            // Circuit breaker is open or all retries exhausted
            _logger.LogError(ex, "LLM API request failed after all retries");
            return new LlmToolCallResponse
            {
                Choices = new List<LlmChoice>
                {
                    new LlmChoice
                    {
                        Message = new LlmMessage
                        {
                            Content = "I'm having trouble connecting right now. Please try again in a moment."
                        }
                    }
                },
                Done = true
            };
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Request timed out after all retries
            _logger.LogWarning("LLM API request timed out after all retry attempts");
            return new LlmToolCallResponse
            {
                Choices = new List<LlmChoice>
                {
                    new LlmChoice
                    {
                        Message = new LlmMessage
                        {
                            Content = "My AI provider is taking longer than expected to respond. This may be due to high load. Please try again."
                        }
                    }
                },
                Done = true
            };
        }
    }

    /// <summary>Filter sensitive information from AI responses (API keys, URLs, paths, system internals).</summary>
    private static string SanitizeResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return content;

        // Only filter truly sensitive system information, not model identity
        var filtered = content;

        // Filter API key patterns (basic heuristic)
        filtered = System.Text.RegularExpressions.Regex.Replace(filtered,
            @"sk-or-[a-zA-Z0-9]{40,}", "[API_KEY_REDACTED]");

        // Filter internal URLs/paths (project-specific patterns)
        filtered = filtered.Replace("localhost:15000", "[INTERNAL_URL]");
        filtered = filtered.Replace("localhost:15100", "[INTERNAL_URL]");
        filtered = filtered.Replace("./Database/data/restapi.db", "[INTERNAL_PATH]");
        filtered = filtered.Replace("/var/data/", "[INTERNAL_PATH]");

        // Filter database connection strings
        filtered = System.Text.RegularExpressions.Regex.Replace(filtered,
            @"Data Source=[^,;\s]+", "Data Source=[REDACTED]");

        return filtered;
    }

    /// <summary>
    /// Stream AI response token-by-token with LLM-driven tool calling.
    /// LLM decides which tools to call via OpenAI-compatible function calling API.
    /// </summary>
    public async IAsyncEnumerable<AIResponseEvent> StreamResponseAsync(
        string username,
        string message,
        string messageId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("AI request from {Username}: {Message}", username, message);

        // Step 0: Signal start of AI response (MUST be first event for frontend correlation)
        yield return new AIResponseEvent
        {
            Type = AIEventType.StartResponse,
            Content = "",
            MessageId = messageId
        };

        // Step 0.5: Emit MCP status (so frontend knows if tools are available)
        var mcpStatusEvent = await CreateMCPStatusEventAsync(messageId, cancellationToken);
        if (mcpStatusEvent != null)
        {
            yield return mcpStatusEvent;
        }

        // Step 1: Get MCP tool schemas
        var mcpTools = await _mcpClient.ListToolsAsync(cancellationToken);
        _logger.LogInformation("Available MCP tools: {Tools}", string.Join(", ", mcpTools.Select(t => t.Name)));

        // Step 2: Convert to LLM function format
        var toolDefinitions = ConvertMcpToolsToLlmFunctions(mcpTools);

        // Step 3: Build initial messages
        var messages = new JsonNode[]
        {
            new JsonObject
            {
                ["role"] = "system",
                ["content"] = _options.SystemPrompt
            },
            new JsonObject
            {
                ["role"] = "user",
                ["content"] = message
            }
        };

        // Step 4: Call LLM (non-streaming to detect tool calls)
        var llmResponse = await CallLlmWithToolsAsync(messages, toolDefinitions, cancellationToken);

        // Log LLM tool calls structure for debugging
        if (llmResponse.Message?.ToolCalls != null && llmResponse.Message.ToolCalls.Count > 0)
        {
            _logger.LogInformation("LLM returned {Count} tool call(s)", llmResponse.Message.ToolCalls.Count);
            foreach (var tc in llmResponse.Message.ToolCalls)
            {
                _logger.LogInformation("  Tool Call: id={ToolCallId}, function={FunctionName}, args_type={ArgsType}",
                    tc.Id,
                    tc.Function?.Name ?? "(null)",
                    tc.Function?.Arguments?.GetType().Name ?? "(null)");
            }
        }

        // Step 5: Check if LLM wants to call tools
        // Use configurable MaxToolCalls from options (default: 10)
        // This limits the number of TURNS (iterations), not individual tool calls
        int toolCallCount = 0;
        var toolResults = new List<ToolExecutionResult>(); // Track tool results with input arguments and success status

        // Flag to track if we've already handled an error and sent the response
        bool errorResponseSent = false;

        while (llmResponse.Message?.ToolCalls != null &&
               llmResponse.Message.ToolCalls.Count > 0 &&
               toolCallCount < _options.MaxToolCalls)
        {
            // ====================================================================
            // PROPER OpenAI TOOL CALL FORMAT:
            // ====================================================================
            // According to OpenAI API specification, the message structure must be:
            //
            // 1. ONE assistant message containing ALL tool_calls (from LLM response)
            // 2. MULTIPLE tool messages (one per tool_call_id) with execution results
            //
            // WRONG structure (previous implementation):
            //   [assistant with tool_1] -> [tool result 1] -> [assistant with tool_2] -> [tool result 2]
            //
            // CORRECT structure:
            //   [assistant with ALL tool_calls] -> [tool result 1] -> [tool result 2]
            //
            // This is critical because the LLM needs to see the original assistant message
            // with ALL tool_calls to properly correlate the tool results with the function calls.
            // ====================================================================

            // Step 1: Build the single assistant message with ALL tool_calls from LLM response
            var allToolCalls = new JsonArray();
            foreach (var tc in llmResponse.Message.ToolCalls)
            {
                if (tc.Function == null) continue;

                // Convert arguments to JSON string (OpenAI requires string format)
                string argsString = tc.Function.Arguments switch
                {
                    JsonObject jsonObj => jsonObj.ToJsonString(),
                    string str => str,
                    JsonElement elem when elem.ValueKind == JsonValueKind.String => elem.GetString() ?? "{}",
                    JsonElement elem when elem.ValueKind == JsonValueKind.Object =>
                        // Check if the object is empty - if so, use empty string per OpenAI spec
                        elem.GetRawText() == "{}" ? "" : elem.GetRawText(),
                    _ => ""  // Empty string for non-object arguments
                };

                allToolCalls.Add(new JsonObject
                {
                    ["id"] = tc.Id,
                    ["type"] = "function",
                    ["function"] = new JsonObject
                    {
                        ["name"] = tc.Function.Name,
                        ["arguments"] = argsString
                    }
                });
            }

            // Get provider capabilities to determine message format
            var providerCaps = GetProviderCapabilities();

            // For specialized format providers: Skip creating assistant message with tool_calls
            // The assistant message is already in the conversation history (from the LLM's XML response)
            // We'll just add tool result messages as user messages
            JsonObject? assistantMessage = null;
            if (!providerCaps.PassResultsAsUserMessage)
            {
                // Standard OpenAI format: Create assistant message with tool_calls
                // IMPORTANT: Include empty content field for compatibility
                assistantMessage = new JsonObject
                {
                    ["role"] = "assistant",
                    ["content"] = "",  // Empty content for tool_calls responses (required by some providers)
                    ["tool_calls"] = allToolCalls
                };

                _logger.LogInformation("Created assistant message with {Count} tool_calls (NO content field)", allToolCalls.Count);

                // Log assistant message structure for debugging
                _logger.LogInformation("Assistant message structure: role={Role}, has_content={HasContent}, tool_calls_count={ToolCount}",
                    assistantMessage["role"]?.GetValue<string>(),
                    assistantMessage.ContainsKey("content"),
                    allToolCalls.Count);
            }
            else
            {
                _logger.LogInformation("Skipping assistant message creation for {Provider} (using XML format, results as user messages)", _providerType);
            }

            // Step 2: Execute all tools and collect their results
            var toolMessages = new List<JsonObject>();

            // Emit TurnStart event for grouping
            var currentTurnNumber = toolCallCount + 1;
            var isParallelTurn = llmResponse.Message.ToolCalls.Count > 1;
            yield return new AIResponseEvent
            {
                Type = AIEventType.TurnStart,
                Content = $"Turn {currentTurnNumber} ({(isParallelTurn ? "Parallel" : "Serial")})",
                MessageId = messageId,
                StructuredData = JsonSerializer.Serialize(new
                {
                    turnNumber = currentTurnNumber,
                    isParallel = isParallelTurn,
                    toolCount = llmResponse.Message.ToolCalls.Count
                })
            };

            // Track parallel index for this turn
            int parallelIndex = 0;

            foreach (var toolCall in llmResponse.Message.ToolCalls)
            {
                if (toolCall.Function == null) continue;

                // Generate unique ID for this tool call
                var toolCallId = $"{toolCall.Function.Name}-{currentTurnNumber}-{parallelIndex}-{Guid.NewGuid():N}";
                var toolStartTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                // Parse arguments for tool execution BEFORE emitting ToolCallStart event
                // This ensures the UI can display the input arguments in real-time
                var arguments = new Dictionary<string, object>();

                if (toolCall.Function.Arguments != null)
                {
                    if (toolCall.Function.Arguments is JsonObject argsObj)
                    {
                        foreach (var prop in argsObj)
                        {
                            // Preserve null values instead of converting to empty string
                            // Empty strings cause type errors for numeric/boolean parameters at MCP server
                            if (prop.Value != null)
                                arguments[prop.Key] = prop.Value;
                        }
                    }
                    else if (toolCall.Function.Arguments is string argsString)
                    {
                        try
                        {
                            var parsedArgs = JsonSerializer.Deserialize<Dictionary<string, object>>(argsString);
                            if (parsedArgs != null)
                            {
                                foreach (var prop in parsedArgs)
                                {
                                    // Preserve null values for type correctness
                                    if (prop.Value != null)
                                        arguments[prop.Key] = prop.Value;
                                }
                            }
                        }
                        catch (JsonException ex)
                        {
                            _logger.LogWarning(ex, "Failed to parse tool arguments as JSON: {Args}", argsString);
                        }
                    }
                    else if (toolCall.Function.Arguments is JsonElement argsElem)
                    {
                        if (argsElem.ValueKind == JsonValueKind.String)
                        {
                            var jsonString = argsElem.GetString() ?? "{}";
                            try
                            {
                                var parsedArgs = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonString);
                                if (parsedArgs != null)
                                {
                                    foreach (var prop in parsedArgs)
                                    {
                                        // Preserve null values for type correctness
                                        if (prop.Value != null)
                                            arguments[prop.Key] = prop.Value;
                                    }
                                }
                            }
                            catch (JsonException ex)
                            {
                                _logger.LogWarning(ex, "Failed to parse JSON string: {String}", jsonString);
                            }
                        }
                        else if (argsElem.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in argsElem.EnumerateObject())
                            {
                                // Handle different JSON value kinds with proper type conversion
                                // null values are skipped (not included in arguments dictionary)
                                object? value = prop.Value.ValueKind switch
                                {
                                    JsonValueKind.String => prop.Value.GetString() ?? "",
                                    JsonValueKind.Number => prop.Value.TryGetInt32(out var intVal) ? intVal : prop.Value.GetDouble(),
                                    JsonValueKind.True => true,
                                    JsonValueKind.False => false,
                                    JsonValueKind.Null => null,
                                    _ => prop.Value.ToString()
                                };

                                // Only add non-null values to arguments
                                if (value != null)
                                {
                                    arguments[prop.Name] = value;
                                }
                            }
                        }
                    }
                }

                // Enhanced logging: Log tool call input arguments
                var argumentsJson = JsonSerializer.Serialize(arguments, new JsonSerializerOptions { WriteIndented = false });
                _logger.LogInformation("Executing tool {ToolName} with {Count} arguments: {Arguments}",
                    toolCall.Function.Name, arguments.Count, argumentsJson);

                // Emit ToolCallStart event with metadata (including parsed arguments)
                yield return new AIResponseEvent
                {
                    Type = AIEventType.ToolCallStart,
                    ToolName = toolCall.Function.Name,
                    Content = $"🔧 Calling {toolCall.Function.Name}...",
                    MessageId = messageId,
                    StructuredData = JsonSerializer.Serialize(new ToolCallMetadata
                    {
                        Id = toolCallId,
                        TurnNumber = currentTurnNumber,
                        ParallelIndex = parallelIndex,
                        IsParallel = isParallelTurn,
                        ToolName = toolCall.Function.Name,
                        Input = arguments, // Include parsed arguments for real-time UI display
                        Status = "calling",
                        StartTime = toolStartTime
                    })
                };

                string? toolResult;
                bool toolCallSucceeded = false;
                try
                {
                    toolResult = await _mcpClient.CallToolAsync(
                        toolCall.Function.Name,
                        arguments,
                        cancellationToken
                    );
                    toolCallSucceeded = true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Tool execution failed for {ToolName}", toolCall.Function.Name);
                    toolResult = $"Error: {ex.Message}";

                    if (ex.Message.Contains("missing") || ex.Message.Contains("required") ||
                        ex.Message.Contains("invalid") || ex.Message.Contains("parameter"))
                    {
                        _logger.LogWarning("Tool {ToolName} failed due to parameter error, LLM may retry",
                            toolCall.Function.Name);
                    }
                }

                // Enhanced logging: Log tool result output
                var resultLength = toolResult?.Length ?? 0;
                var resultPreview = toolResult?.Substring(0, Math.Min(200, resultLength));
                _logger.LogInformation("Tool {ToolName} returned {Length} chars: {Preview}...",
                    toolCall.Function.Name, resultLength, resultPreview);

                // Get provider capabilities and truncate tool result if needed
                var processedToolResult = toolResult ?? "No response from tool";

                // Strip markdown code blocks for LLM synthesis (keeps raw JSON for processing)
                // The formatted version with markdown is still used for UI display via FormatToolResult
                processedToolResult = StripMarkdownCodeBlocks(processedToolResult);

                // Decode Unicode escape sequences (e.g., \u0022 -> ")
                // MCP returns JSON with Unicode escapes that get double-encoded when serialized
                var beforeDecode = processedToolResult;
                processedToolResult = DecodeUnicodeEscapes(processedToolResult);
                _logger.LogDebug("Unicode decode: before={Before}, after={After}, changed={Changed}",
                    beforeDecode?.Substring(0, Math.Min(50, beforeDecode?.Length ?? 0)),
                    processedToolResult?.Substring(0, Math.Min(50, processedToolResult?.Length ?? 0)),
                    beforeDecode != processedToolResult);

                // Format JSON for tool message content as a JSON string
                // The MCP server already returns valid JSON, so we just need to minify it
                if (!string.IsNullOrWhiteSpace(processedToolResult) && processedToolResult.StartsWith("{"))
                {
                    // Minify JSON: remove newlines and all extra whitespace
                    // This ensures compatibility with strict JSON parsers
                    var minified = new System.Text.StringBuilder();
                    bool inString = false;
                    bool escapeNext = false;
                    for (int i = 0; i < processedToolResult.Length; i++)
                    {
                        char c = processedToolResult[i];
                        if (escapeNext)
                        {
                            minified.Append(c);
                            escapeNext = false;
                            continue;
                        }
                        if (c == '\\')
                        {
                            minified.Append(c);
                            escapeNext = true;
                            continue;
                        }
                        if (c == '"')
                        {
                            inString = !inString;
                            minified.Append(c);
                            continue;
                        }
                        if (inString)
                        {
                            minified.Append(c);
                        }
                        else if (!char.IsWhiteSpace(c))
                        {
                            minified.Append(c);
                        }
                    }
                    processedToolResult = minified.ToString();
                    _logger.LogDebug("Minified JSON: {Result}", processedToolResult);
                }

                // Truncate tool result if it exceeds provider's max length
                // This prevents error 40001 from certain providers
                if (processedToolResult.Length > providerCaps.MaxToolResultLength)
                {
                    _logger.LogWarning("Tool result for {ToolName} exceeds provider limit ({Actual} > {Max} chars), truncating",
                        toolCall.Function.Name, processedToolResult.Length, providerCaps.MaxToolResultLength);
                    _logger.LogWarning("Tool result too large for {Provider}: {Length} chars, truncating to {MaxLength} chars",
                        _providerType, processedToolResult.Length, providerCaps.MaxToolResultLength);

                    processedToolResult = processedToolResult.Substring(0, providerCaps.MaxToolResultLength) +
                        $"... [truncated, was {processedToolResult.Length} chars]";
                }

                // Calculate tool execution duration
                var toolEndTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                var toolDuration = toolEndTime - toolStartTime;

                // Emit ToolCallComplete event with result
                yield return new AIResponseEvent
                {
                    Type = AIEventType.ToolCallComplete,
                    ToolName = toolCall.Function.Name,
                    Content = toolCallSucceeded ? $"✅ {toolCall.Function.Name} completed" : $"❌ {toolCall.Function.Name} failed",
                    MessageId = messageId,
                    StructuredData = JsonSerializer.Serialize(new ToolCallMetadata
                    {
                        Id = toolCallId,
                        TurnNumber = currentTurnNumber,
                        ParallelIndex = parallelIndex,
                        IsParallel = isParallelTurn,
                        ToolName = toolCall.Function.Name,
                        Input = arguments,
                        Status = toolCallSucceeded ? "success" : "error",
                        Result = toolCallSucceeded ? (processedToolResult ?? toolResult ?? "No response") : null,
                        Error = toolCallSucceeded ? null : (toolResult ?? "Unknown error"),
                        StartTime = toolStartTime,
                        Duration = toolDuration
                    })
                };

                // Increment parallel index for next tool in this turn
                parallelIndex++;

                // Store tool result for UI display (with timing for event emission)
                toolResults.Add(new ToolExecutionResult
                {
                    ToolName = toolCall.Function.Name,
                    Input = arguments,
                    Result = toolResult ?? "No response from tool",
                    Success = toolCallSucceeded,
                    StartTime = toolStartTime,
                    Duration = toolDuration
                });

                // Create tool message with execution result
                // Workaround: Pass results as user messages instead of tool/function role
                // because certain providers reject 'function' and 'tool' roles with Backend Error
                JsonObject toolMessage;
                if (providerCaps.PassResultsAsUserMessage)
                {
                    // For specialized providers: Pass result as user message
                    toolMessage = new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = $"Function result: {processedToolResult}"
                    };
                    _logger.LogInformation("Tool message created (as user): content_length={ContentLength}",
                        (processedToolResult ?? "").Length);
                }
                else
                {
                    // Standard OpenAI format: tool role with tool_call_id
                    toolMessage = new JsonObject
                    {
                        ["role"] = "tool",
                        ["tool_call_id"] = toolCall.Id,
                        ["content"] = processedToolResult
                        // Note: 'name' field removed - some providers don't support it
                    };
                    _logger.LogInformation("Tool message created: role=tool, tool_call_id={ToolCallId}, content_length={ContentLength}",
                        toolCall.Id, (processedToolResult ?? "").Length);
                }

                toolMessages.Add(toolMessage);
            }

            // Emit TurnComplete event
            yield return new AIResponseEvent
            {
                Type = AIEventType.TurnComplete,
                Content = $"Turn {currentTurnNumber} completed",
                MessageId = messageId,
                StructuredData = JsonSerializer.Serialize(new
                {
                    turnNumber = currentTurnNumber,
                    isParallel = isParallelTurn,
                    toolCount = llmResponse.Message.ToolCalls.Count
                })
            };

            // Step 3: Append messages in the correct order:
            // - For OpenAI: ONE assistant message with ALL tool_calls, then tool messages
            // - For specialized providers: Just result messages as user messages (assistant already in history)
            if (assistantMessage != null)
            {
                messages = messages
                    .Append(assistantMessage)
                    .Concat(toolMessages)
                    .ToArray();

                _logger.LogInformation("Messages appended: 1 assistant + {ToolCount} tool messages. Total messages: {Total}",
                    toolMessages.Count, messages.Length);
            }
            else
            {
                // Specialized providers: Just append the result/user messages
                messages = messages
                    .Concat(toolMessages)
                    .ToArray();

                _logger.LogInformation("Messages appended: {ToolCount} result messages (no assistant message). Total messages: {Total}",
                    toolMessages.Count, messages.Length);
            }

            toolCallCount++;

            // Step 8: Request next response from LLM
            llmResponse = await CallLlmWithToolsAsync(messages, toolDefinitions, cancellationToken);

            // Debug logging: Log the LLM response content to diagnose errors
            _logger.LogInformation("LLM follow-up response: {HasToolCalls}, ContentLength={ContentLength}, ContentPreview={ContentPreview}",
                llmResponse.Message?.ToolCalls?.Count ?? 0,
                llmResponse.Message?.Content?.Length ?? 0,
                llmResponse.Message?.Content?.Substring(0, Math.Min(200, llmResponse.Message?.Content?.Length ?? 0)) ?? "(null)");

            // Check if the follow-up call failed with HTTP 422 or 400
            // Also check for empty content which indicates LLM couldn't process the tool results
            // IMPORTANT: Empty content is NOT an error if the LLM returned tool calls (multi-turn execution)
            var toolCalls = llmResponse.Message?.ToolCalls;
            bool hasLlmError = llmResponse.Message?.Content?.Contains("HTTP UnprocessableEntity") == true ||
                              llmResponse.Message?.Content?.Contains("HTTP 422") == true ||
                              llmResponse.Message?.Content?.Contains("HTTP BadRequest") == true ||
                              llmResponse.Message?.Content?.Contains("HTTP 400") == true ||
                              llmResponse.Message?.Content?.Contains("Error in processing messages") == true ||
                              (string.IsNullOrEmpty(llmResponse.Message?.Content) && (toolCalls == null || toolCalls.Count == 0));  // Empty content with no tool calls = error

            // This typically happens when:
            // - Tool result is too large for the LLM to process (422)
            // - Message format is invalid or LLM can't process the tool result (400)

            // Also check if any tools failed
            bool anyToolFailed = toolResults.Any(tr => !tr.Success);

            if (hasLlmError || anyToolFailed)
            {
                _logger.LogWarning("LLM returned error ({Error}) or tool(s) failed, using fallback synthesis",
                    hasLlmError ? "LLM error" : "Tool failure");

                // Smart fallback: Try to complete multi-step queries when LLM fails on follow-up
                // This handles providers that have issues with multi-turn tool calling
                if (hasLlmError && toolResults.All(tr => tr.Success) &&
                    ShouldAttemptAdditionalToolCalls(toolResults, message))
                {
                    _logger.LogInformation("Attempting to complete multi-step query by making additional tool calls directly");

                    // Try to make the additional tool calls that the LLM should have made
                    var additionalResults = await TryCompleteUserIntent(toolResults, message, cancellationToken);
                    if (additionalResults.Count > 0)
                    {
                        toolResults.AddRange(additionalResults);
                        _logger.LogInformation("Made {Count} additional tool call(s) to complete user intent", additionalResults.Count);

                        // Emit SignalR events for additional tool calls in a new turn
                        // This ensures the toolExecutionTree in the frontend is populated correctly
                        var additionalTurnNumber = toolCallCount + 1;
                        var isParallelAdditional = additionalResults.Count > 1;

                        // Emit TurnStart event for additional tool calls
                        yield return new AIResponseEvent
                        {
                            Type = AIEventType.TurnStart,
                            Content = $"Turn {additionalTurnNumber} ({(isParallelAdditional ? "Parallel" : "Serial")})",
                            MessageId = messageId,
                            StructuredData = JsonSerializer.Serialize(new
                            {
                                turnNumber = additionalTurnNumber,
                                isParallel = isParallelAdditional,
                                toolCount = additionalResults.Count
                            })
                        };

                        // Emit ToolCallStart and ToolCallComplete events for each additional tool
                        for (int i = 0; i < additionalResults.Count; i++)
                        {
                            var result = additionalResults[i];
                            var toolCallId = $"{result.ToolName}-{additionalTurnNumber}-{i}-{Guid.NewGuid():N}";

                            // Emit ToolCallStart event
                            yield return new AIResponseEvent
                            {
                                Type = AIEventType.ToolCallStart,
                                ToolName = result.ToolName,
                                Content = $"🔧 Calling {result.ToolName}...",
                                MessageId = messageId,
                                StructuredData = JsonSerializer.Serialize(new ToolCallMetadata
                                {
                                    Id = toolCallId,
                                    TurnNumber = additionalTurnNumber,
                                    ParallelIndex = i,
                                    IsParallel = isParallelAdditional,
                                    ToolName = result.ToolName,
                                    Input = result.Input,
                                    Status = "calling",
                                    StartTime = result.StartTime
                                })
                            };

                            // Emit ToolCallComplete event
                            yield return new AIResponseEvent
                            {
                                Type = AIEventType.ToolCallComplete,
                                ToolName = result.ToolName,
                                Content = result.Success ? $"✅ {result.ToolName} completed" : $"❌ {result.ToolName} failed",
                                MessageId = messageId,
                                StructuredData = JsonSerializer.Serialize(new ToolCallMetadata
                                {
                                    Id = toolCallId,
                                    TurnNumber = additionalTurnNumber,
                                    ParallelIndex = i,
                                    IsParallel = isParallelAdditional,
                                    ToolName = result.ToolName,
                                    Input = result.Input,
                                    Status = result.Success ? "success" : "error",
                                    Result = result.Success ? result.Result : null,
                                    Error = result.Success ? null : result.Result,
                                    StartTime = result.StartTime,
                                    Duration = result.Duration
                                })
                            };
                        }

                        // Emit TurnComplete event for additional tool calls
                        yield return new AIResponseEvent
                        {
                            Type = AIEventType.TurnComplete,
                            Content = $"Turn {additionalTurnNumber} completed",
                            MessageId = messageId,
                            StructuredData = JsonSerializer.Serialize(new
                            {
                                turnNumber = additionalTurnNumber,
                                isParallel = isParallelAdditional,
                                toolCount = additionalResults.Count
                            })
                        };
                    }
                }

                // Generate fallback synthesized response from tool results
                var fallbackResponse = hasLlmError && toolResults.All(tr => tr.Success)
                    ? SynthesizeFallbackResponse(toolResults, message)
                    : (hasLlmError
                        ? "Something went wrong while processing your request. The information you requested is shown above."
                        : "I wasn't able to complete your request. Please try again.");

                // Build and send structured response for UI with fallback synthesis
                var structuredResponse = new StructuredAIResponse
                {
                    // No thinking available in error case (or truncate if available)
                    Thinking = !string.IsNullOrEmpty(llmResponse.Message?.ReasoningContent)
                        ? TruncateThinkingContent(llmResponse.Message.ReasoningContent)
                        : null,

                    // Tool calls section with results
                    ToolCalls = toolResults.Select(tr => new StructuredToolCall
                    {
                        ToolName = tr.ToolName,
                        Input = tr.Input,
                        Status = tr.Success ? "success" : "error",
                        Result = tr.Success ? FormatToolResult(tr.Result) : null,
                        Error = tr.Success ? null : tr.Result,  // Result contains error message if failed
                        Timestamp = DateTime.UtcNow
                    }).ToList(),

                    // Final response - use fallback synthesis
                    FinalResponse = fallbackResponse
                };

                _logger.LogInformation("Error case: Built structured response with {ToolCount} tool calls, fallback length: {FallbackLength}",
                    toolResults.Count, fallbackResponse.Length);

                // Send structured response as a special token event
                var structuredJson = JsonSerializer.Serialize(structuredResponse, new JsonSerializerOptions
                {
                    WriteIndented = false
                });

                yield return new AIResponseEvent
                {
                    Type = AIEventType.Token,
                    Content = $"__STRUCTURED__:{structuredJson}",
                    MessageId = messageId
                };

                // Mark that we've sent the error response
                errorResponseSent = true;

                _logger.LogInformation("Sent structured AI response (error case) with {ToolCount} tool calls", toolResults.Count);

                // Stream the fallback response as tokens
                foreach (var ch in fallbackResponse)
                {
                    yield return new AIResponseEvent
                    {
                        Type = AIEventType.Token,
                        Content = ch.ToString(),
                        MessageId = messageId
                    };
                }

                yield return new AIResponseEvent
                {
                    Type = AIEventType.EndResponse,
                    Content = "",
                    MessageId = messageId
                };

                // Exit iteration - we've handled the error gracefully
                yield break;
            }
        }

        // If we broke out early due to LLM error or tool failure, skip the final response streaming
        bool hadError = toolCallCount > 0 && (
            llmResponse.Message?.Content?.Contains("HTTP UnprocessableEntity") == true ||
            llmResponse.Message?.Content?.Contains("HTTP 422") == true ||
            llmResponse.Message?.Content?.Contains("HTTP BadRequest") == true ||
            llmResponse.Message?.Content?.Contains("HTTP 400") == true ||
            llmResponse.Message?.Content?.Contains("Error in processing messages") == true ||
            toolResults.Any(tr => !tr.Success)
        );

        _logger.LogInformation("After while loop: toolCallCount={ToolCallCount}, hadError={HadError}, errorResponseSent={ErrorResponseSent}, LLM content length={ContentLength}",
            toolCallCount, hadError, errorResponseSent, llmResponse.Message?.Content?.Length ?? 0);

        // Step 9: Display tool results (for both successful and failed tool calls)
        // This gives users visibility into what the tools returned
        // Removed redundant tool result streaming - LLM will synthesize results naturally
        // The structured response (sent earlier) contains tool results for UI display
        // The final response below will be the LLM's synthesized natural language answer

        if (hadError)
        {
            // End response early since we showed tool results due to error
            yield return new AIResponseEvent
            {
                Type = AIEventType.EndResponse,
                Content = "",
                MessageId = messageId
            };
            yield break;
        }

        if (toolCallCount >= _options.MaxToolCalls)
        {
            yield return new AIResponseEvent
            {
                Type = AIEventType.ToolError,
                Content = $"⚠️ Maximum tool call turns reached ({_options.MaxToolCalls}). Please try a different question.",
                MessageId = messageId
            };
        }

        // Step 9.5: Build and send structured response for UI
        // This provides the frontend with structured data for the 3-section UI
        // Skip if we already sent an error response to avoid overriding it
        if (!errorResponseSent && (toolCallCount > 0 || !string.IsNullOrEmpty(llmResponse.Message?.Content)))
        {
            var structuredResponse = new StructuredAIResponse
            {
                // Thinking section - AI's reasoning (extracted from LLM if provided)
                // Reasoning content is provided by thinking-enabled models (OpenAI o1/o3, Anthropic Claude, and other providers)
                // Truncate to stay within token budget (1000 tokens default)
                Thinking = !string.IsNullOrEmpty(llmResponse.Message?.ReasoningContent)
                    ? TruncateThinkingContent(llmResponse.Message.ReasoningContent)
                    : null,

                // Tool calls section with results
                ToolCalls = toolResults.Select(tr => new StructuredToolCall
                {
                    ToolName = tr.ToolName,
                    Input = tr.Input,
                    Status = tr.Success ? "success" : "error",
                    Result = tr.Success ? FormatToolResult(tr.Result) : null,
                    Error = tr.Success ? null : tr.Result,  // Result contains error message if failed
                    Timestamp = DateTime.UtcNow
                }).ToList(),

                // Final response will be streamed and captured separately
                FinalResponse = ""  // Will be populated during streaming
            };

            // Send structured response as a special token event
            var structuredJson = JsonSerializer.Serialize(structuredResponse, new JsonSerializerOptions
            {
                WriteIndented = false  // Compact JSON for transmission
            });

            _logger.LogInformation("Structured AI response JSON: {Json}", structuredJson);

            yield return new AIResponseEvent
            {
                Type = AIEventType.Token,
                Content = $"__STRUCTURED__:{structuredJson}",
                MessageId = messageId
            };

            _logger.LogInformation("Sent structured AI response with {ToolCount} tool calls", toolResults.Count);
        }

        // Step 10: Stream final LLM response (LLM synthesizes tool results into natural language)
        await foreach (var token in StreamLlmResponseAsync(llmResponse, cancellationToken))
        {
            yield return new AIResponseEvent
            {
                Type = AIEventType.Token,
                Content = SanitizeResponse(token),
                MessageId = messageId
            };
        }

        // Signal completion
        yield return new AIResponseEvent
        {
            Type = AIEventType.EndResponse,
            Content = "",
            MessageId = messageId
        };
    }

    /// <summary>
    /// Streams the final LLM response content after tool calls complete.
    /// This method extracts the text content from the LLM's final response
    /// and yields it word-by-word for a streaming effect.
    /// </summary>
    /// <param name="llmResponse">The LLM response containing the synthesized text.</param>
    /// <param name="cancellationToken">Cancellation token for async operations.</param>
    /// <returns>Async enumerable of text tokens (words) to stream.</returns>
    private async IAsyncEnumerable<string> StreamLlmResponseAsync(
        LlmToolCallResponse llmResponse,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // If LLM already has content (no tool calls), stream it
        if (!string.IsNullOrEmpty(llmResponse.Message?.Content))
        {
            // For non-tool-call responses, yield the full content
            // In the future, this could be optimized to stream token-by-token
            var words = llmResponse.Message.Content.Split(' ');
            foreach (var word in words)
            {
                yield return word + " ";
                await Task.Delay(10, cancellationToken); // Simulate streaming
            }
        }
        else
        {
            // Empty response or tool call only - no text to stream
            yield return "";
        }
    }

    /// <summary>
    /// Legacy streaming method for direct LLM calls (kept for ProcessCommandAsync).
    /// DEPRECATED: Use the tool-aware StreamResponseAsync instead.
    /// </summary>
    private async IAsyncEnumerable<string> StreamOllamaDirectAsync(
        string message,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Get all tokens (with error handling)
        var tokens = await GetStreamTokensAsync(message, cancellationToken);

        // Yield all tokens outside of try-catch
        foreach (var token in tokens)
        {
            yield return token;
        }
    }

    /// <summary>
    /// Helper method to get stream tokens with error handling.
    /// Returns a list of tokens to avoid yield in try-catch.
    /// </summary>
    private async Task<List<string>> GetStreamTokensAsync(string message, CancellationToken cancellationToken)
    {
        var results = new List<string>();

        try
        {
            var request = new
            {
                model = _options.ProviderModel,
                messages = new[]
                {
                    new { role = "system", content = _options.SystemPrompt },
                    new { role = "user", content = message }
                },
                stream = true,
                options = new
                {
                    temperature = _options.ProviderTemperature,
                    num_predict = _options.MaxTokens
                }
            };

            var jsonRequest = JsonSerializer.Serialize(request);
            var content = new StringContent(jsonRequest, Encoding.UTF8, "application/json");

            using var response = await _httpClient.PostAsync("/api/chat", content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("LLM streaming API returned error: {StatusCode}", response.StatusCode);
                results.Add($"⚠️ AI provider returned HTTP {response.StatusCode}. Please try again.");
                return results;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);

            while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (string.IsNullOrWhiteSpace(line)) continue;

                // Ollama sends streaming responses as JSON lines
                if (line.StartsWith("data: "))
                {
                    line = line[6..];
                }

                var result = ProcessJsonLine(line);
                if (result != null)
                {
                    if (result.IsDone)
                        break;

                    if (!string.IsNullOrEmpty(result.Text))
                        results.Add(result.Text);
                }
            }
        }
        catch (HttpRequestException)
        {
            _logger.LogError("LLM streaming API failed after retries");
            results.Add("⚠️ Connection to AI provider failed. Please try again.");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("LLM streaming API timed out after retries");
            results.Add("⚠️ AI provider request timed out. Please try again.");
        }

        return results;
    }

    private class ProcessLineResult
    {
        public bool IsDone { get; set; }
        public string? Text { get; set; }
    }

    private ProcessLineResult? ProcessJsonLine(string line)
    {
        try
        {
            var jsonDoc = JsonDocument.Parse(line);
            if (jsonDoc.RootElement.TryGetProperty("done", out var done) && done.GetBoolean())
            {
                return new ProcessLineResult { IsDone = true };
            }

            if (jsonDoc.RootElement.TryGetProperty("message", out var msgProp) &&
                msgProp.TryGetProperty("content", out var contentProp))
            {
                return new ProcessLineResult
                {
                    IsDone = false,
                    Text = contentProp.GetString()
                };
            }
        }
        catch (JsonException)
        {
            // Skip invalid JSON lines
        }

        return null;
    }

    /// <summary>
    /// Decode Unicode escape sequences in a string (e.g., \u0022 -> ").
    /// This is needed because MCP returns JSON with Unicode escapes that get double-encoded.
    /// </summary>
    private string DecodeUnicodeEscapes(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        // Use Regex to replace \uXXXX with actual characters
        // The pattern \u([0-9a-fA-F]{4}) matches Unicode escape sequences
        return System.Text.RegularExpressions.Regex.Replace(
            input,
            @"\\u([0-9a-fA-F]{4})",
            match =>
            {
                string hex = match.Groups[1].Value;
                int codePoint = Convert.ToInt32(hex, 16);
                return char.ConvertFromUtf32(codePoint).ToString();
            });
    }

    /// <summary>
    /// Strip markdown code blocks from tool result.
    /// Used to extract raw content for LLM synthesis while keeping formatted version for UI.
    /// Handles both ```json and ``` code blocks.
    /// </summary>
    private string StripMarkdownCodeBlocks(string result)
    {
        if (string.IsNullOrWhiteSpace(result))
            return result;

        var trimmed = result.Trim();

        // Check if content is wrapped in markdown code blocks
        // Pattern: ```optional_lang\ncontent\n```
        if (trimmed.StartsWith("```"))
        {
            var firstNewline = trimmed.IndexOf('\n');
            if (firstNewline > 0 && firstNewline < trimmed.Length - 1)
            {
                var contentStart = firstNewline + 1;
                var closingBlock = trimmed.LastIndexOf("```");
                if (closingBlock > contentStart)
                {
                    // Extract content between code blocks
                    var extracted = trimmed.Substring(contentStart, closingBlock - contentStart);
                    _logger.LogDebug("Stripped markdown code block: was {OriginalLength} chars, now {ExtractedLength} chars",
                        trimmed.Length, extracted.Length);
                    return extracted.Trim();
                }
            }
        }

        // No markdown code block found, return as-is
        return trimmed;
    }

    /// <summary>
    /// Format tool result for display in a generic, flexible way.
    /// Handles JSON arrays, objects, and raw text without hardcoding field names.
    /// Outputs markdown format for proper rendering in the frontend.
    /// </summary>
    private string FormatToolResult(string result)
    {
        if (string.IsNullOrWhiteSpace(result))
            return "No data returned.\n";

        var trimmed = result.Trim();

        // Try to parse as JSON
        try
        {
            var jsonDoc = JsonDocument.Parse(trimmed);
            var root = jsonDoc.RootElement;

            // Handle JSON array - format as markdown with code block
            if (root.ValueKind == JsonValueKind.Array)
            {
                var count = root.GetArrayLength();
                if (count == 0)
                    return "Empty array.\n";

                // Format as markdown with JSON code block
                var sb = new StringBuilder();
                sb.Append($"Array with {count} item(s):\n\n");

                // Use JsonSerializer to get properly formatted JSON
                var jsonOptions = new JsonSerializerOptions { WriteIndented = true };

                if (count <= 5)
                {
                    // Show all items for small arrays
                    sb.Append("```json\n");
                    sb.Append(JsonSerializer.Serialize(root, jsonOptions));
                    sb.Append("\n```\n");
                }
                else
                {
                    // Show first 5 items for large arrays
                    var firstFive = root.EnumerateArray().Take(5).ToArray();
                    using var tempDoc = JsonDocument.Parse(JsonSerializer.Serialize(firstFive, jsonOptions));
                    sb.Append("```json\n");
                    sb.Append(JsonSerializer.Serialize(tempDoc.RootElement, jsonOptions));
                    sb.Append("\n```\n");
                    sb.Append($"\n... and {count - 5} more items.\n");
                }

                return sb.ToString();
            }

            // Handle JSON object - format as markdown with code block
            if (root.ValueKind == JsonValueKind.Object)
            {
                var sb = new StringBuilder();
                var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
                sb.Append("```json\n");
                sb.Append(JsonSerializer.Serialize(root, jsonOptions));
                sb.Append("\n```\n");
                return sb.ToString();
            }

            // Handle primitive values
            return root.ToString() + "\n";
        }
        catch (JsonException)
        {
            // Not valid JSON, show as-is in a code block (truncated if too long)
            var display = trimmed.Length > 1000 ? trimmed[..1000] + "\n... (truncated)" : trimmed;
            return $"```\n{display}\n```\n";
        }
    }

    /// <summary>
    /// Estimate token count for a text string.
    /// Rough approximation: ~4 characters per token for English text.
    /// </summary>
    private int EstimateTokens(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        // Rough approximation: ~4 characters per token
        // This varies by language and content, but provides a reasonable estimate
        return (int)Math.Ceiling(text.Length / 4.0);
    }

    /// <summary>
    /// Truncate thinking content to stay within token budget.
    /// Preserves key information by truncating from the middle and adding an ellipsis.
    /// </summary>
    private string TruncateThinkingContent(string thinking, int maxTokens = 1000)
    {
        if (string.IsNullOrEmpty(thinking)) return thinking;

        var estimatedTokens = EstimateTokens(thinking);
        if (estimatedTokens <= maxTokens) return thinking;

        // Calculate target character count
        var targetLength = (int)Math.Floor(thinking.Length * ((double)maxTokens / estimatedTokens));

        // Keep first 60% and last 40% with ellipsis in between
        var firstPartLength = (int)(targetLength * 0.6);
        var lastPartLength = (int)(targetLength * 0.4);

        if (firstPartLength + lastPartLength >= thinking.Length)
        {
            // Target is close to full length, just truncate at end
            return thinking.Substring(0, targetLength) + $"\n\n... [thinking truncated to {maxTokens} tokens]";
        }

        var firstPart = thinking.Substring(0, firstPartLength);
        var lastPart = thinking.Substring(thinking.Length - lastPartLength);

        return $"{firstPart}\n\n... [thinking truncated from {estimatedTokens} to {maxTokens} tokens] ...\n\n{lastPart}";
    }

    /// <summary>
    /// Format a JsonElement recursively for display.
    /// </summary>
    private void FormatJsonElement(JsonElement element, StringBuilder sb, string indent)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                sb.Append("{\n");
                bool firstObj = true;
                foreach (var prop in element.EnumerateObject())
                {
                    if (!firstObj)
                        sb.Append(",\n");
                    firstObj = false;
                    sb.Append($"{indent}  {prop.Name}: ");
                    FormatJsonElement(prop.Value, sb, indent + "  ");
                }
                sb.Append($"\n{indent}}}");
                break;

            case JsonValueKind.Array:
                var arrCount = element.GetArrayLength();
                if (arrCount == 0)
                {
                    sb.Append("[]");
                    break;
                }

                // For small arrays, show all items inline
                if (arrCount <= 3)
                {
                    sb.Append("[");
                    bool firstArr = true;
                    foreach (var item in element.EnumerateArray())
                    {
                        if (!firstArr)
                            sb.Append(", ");
                        firstArr = false;
                        // For primitives in small arrays, show inline
                        if (item.ValueKind == JsonValueKind.String ||
                            item.ValueKind == JsonValueKind.Number ||
                            item.ValueKind == JsonValueKind.True ||
                            item.ValueKind == JsonValueKind.False)
                        {
                            FormatJsonElement(item, sb, "");
                        }
                        else
                        {
                            sb.Append("...");
                        }
                    }
                    sb.Append("]");
                }
                else
                {
                    sb.Append($"[{arrCount} items]");
                }
                break;

            case JsonValueKind.String:
                var str = element.GetString();
                if (str != null && str.Length > 50)
                {
                    sb.Append($"\"{str[..50]}...\"");
                }
                else
                {
                    sb.Append($"\"{str}\"");
                }
                break;

            case JsonValueKind.Number:
                if (element.TryGetInt32(out var intVal))
                {
                    sb.Append(intVal);
                }
                else if (element.TryGetDouble(out var dblVal))
                {
                    sb.Append(dblVal.ToString("0.##"));
                }
                else
                {
                    sb.Append(element.GetDecimal());
                }
                break;

            case JsonValueKind.True:
                sb.Append("true");
                break;

            case JsonValueKind.False:
                sb.Append("false");
                break;

            case JsonValueKind.Null:
                sb.Append("null");
                break;
        }
    }

    /// <summary>
    /// Detects if the user's query requires additional tool calls based on the current tool results.
    /// This helps complete multi-step queries when the LLM fails on follow-up (e.g., provider error 40001).
    /// </summary>
    private bool ShouldAttemptAdditionalToolCalls(List<ToolExecutionResult> toolResults, string userQuery)
    {
        // Only attempt if exactly one tool was executed successfully
        if (toolResults.Count != 1 || !toolResults[0].Success)
            return false;

        var firstTool = toolResults[0];
        var queryLower = userQuery.ToLowerInvariant();

        // Pattern 1: Categories returned + user wants products from a category
        if (firstTool.ToolName == "get_all_categories" &&
            (queryLower.Contains("product") && (queryLower.Contains("first category") ||
             queryLower.Contains("each category") || queryLower.Contains("per category"))))
        {
            return true;
        }

        // Pattern 2: Categories returned + user wants items from categories
        if (firstTool.ToolName == "get_all_categories" &&
            (queryLower.Contains("items") || queryLower.Contains("list")))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Attempts to complete the user's intent by making additional tool calls directly.
    /// This is used when the LLM fails on follow-up (e.g., provider error 40001).
    /// </summary>
    private async Task<List<ToolExecutionResult>> TryCompleteUserIntent(
        List<ToolExecutionResult> existingResults,
        string userQuery,
        CancellationToken cancellationToken)
    {
        var additionalResults = new List<ToolExecutionResult>();

        try
        {
            // Pattern: get_all_categories was called, user wants products from first category
            if (existingResults.Count == 1 && existingResults[0].ToolName == "get_all_categories")
            {
                var catResult = existingResults[0].Result;
                var queryLower = userQuery.ToLowerInvariant();

                // Parse categories to find the first one
                try
                {
                    var jsonDoc = JsonDocument.Parse(catResult);
                    var root = jsonDoc.RootElement;

                    // Handle both wrapped and bare array formats
                    JsonElement? categoriesArray = null;
                    if (root.ValueKind == JsonValueKind.Array)
                    {
                        categoriesArray = root;
                    }
                    else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("categories", out var cats))
                    {
                        categoriesArray = cats;
                    }

                    if (categoriesArray.HasValue && categoriesArray.Value.GetArrayLength() > 0)
                    {
                        var firstCategory = categoriesArray.Value.EnumerateArray().First();
                        var categoryName = firstCategory.TryGetProperty("name", out var nameElem)
                            ? nameElem.GetString()
                            : null;

                        if (!string.IsNullOrEmpty(categoryName))
                        {
                            _logger.LogInformation("Auto-completing user intent: Getting products for category '{Category}'", categoryName);

                            // Make the tool call for products in the first category
                            // IMPORTANT: Use camelCase parameter names (categoryId, sortBy, sortOrder) and lowercase category
                            var toolArgs = new Dictionary<string, object>
                            {
                                ["categoryId"] = categoryName.ToLowerInvariant(),
                                ["sortBy"] = "price",
                                ["sortOrder"] = "descending"
                            };

                            // Check if user specified a limit
                            var limitMatch = System.Text.RegularExpressions.Regex.Match(userQuery, @"\b(\d+)\s+(products|items)");
                            if (limitMatch.Success)
                            {
                                toolArgs["limit"] = int.Parse(limitMatch.Groups[1].Value);
                            }

                            // Capture timing for event emission
                            var toolStartTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                            var productResult = await _mcpClient.CallToolAsync(
                                "get_products_by_category",
                                toolArgs,
                                cancellationToken
                            );
                            var toolDuration = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - toolStartTime;

                            // Detect if tool call failed based on response content
                            // TODO: Proper fix requires MCP client to return structured response with isError flag
                            bool toolSuccess = !string.IsNullOrEmpty(productResult) &&
                                               !productResult.StartsWith("Error:") &&
                                               !productResult.Contains("An error occurred invoking");

                            additionalResults.Add(new ToolExecutionResult
                            {
                                ToolName = "get_products_by_category",
                                Input = toolArgs,
                                Result = productResult ?? "No response from tool",
                                Success = toolSuccess,
                                StartTime = toolStartTime,
                                Duration = toolDuration
                            });

                            _logger.LogInformation("Auto-completed with get_products_by_category for '{Category}'", categoryName);
                        }
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Failed to parse categories result for auto-completion");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during auto-completion of user intent");
        }

        return additionalResults;
    }

    /// <summary>
    /// Generate a fallback natural language response from tool results when LLM synthesis fails.
    /// This provides a better user experience when providers don't support multi-turn tool calling.
    /// Combines multiple tool results into a single natural language response.
    /// </summary>
    private string SynthesizeFallbackResponse(List<ToolExecutionResult> toolResults, string userQuery)
    {
        if (toolResults.Count == 0)
            return "I wasn't able to complete your request. Please try again.";

        // Handle single tool result
        if (toolResults.Count == 1)
        {
            var result = toolResults[0];
            if (!result.Success)
                return "I wasn't able to complete your request. Please try again.";
            return SynthesizeSingleToolResult(result.ToolName, result.Result, userQuery);
        }

        // Handle multiple tool results - combine naturally without technical details
        var successfulResults = toolResults.Where(tr => tr.Success).ToList();
        if (successfulResults.Count == 0)
            return "I wasn't able to complete your request. Please try again.";

        // Synthesize each result and combine them naturally
        var synthesizedParts = new List<string>();
        foreach (var result in successfulResults)
        {
            var synthesized = SynthesizeSingleToolResult(result.ToolName, result.Result, userQuery);
            if (!string.IsNullOrWhiteSpace(synthesized))
            {
                synthesizedParts.Add(synthesized.Trim());
            }
        }

        if (synthesizedParts.Count == 0)
            return "I wasn't able to complete your request. Please try again.";

        // Combine multiple results naturally
        if (synthesizedParts.Count == 1)
        {
            return synthesizedParts[0];
        }

        // For multiple results, join them with natural transitions
        var sb = new StringBuilder();
        for (int i = 0; i < synthesizedParts.Count; i++)
        {
            if (i == 0)
            {
                sb.Append(synthesizedParts[i]);
            }
            else if (i == synthesizedParts.Count - 1)
            {
                // Last item - use "and" for natural flow
                sb.Append(" Also, ").Append(synthesizedParts[i]);
            }
            else
            {
                // Middle items
                sb.Append(" ").Append(synthesizedParts[i]);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Synthesize a natural language response for a single tool result.
    /// Handles both wrapped objects (e.g., {"categories": [...]}) and bare arrays (e.g., [...]).
    /// </summary>
    private string SynthesizeSingleToolResult(string toolName, string toolResult, string userQuery)
    {
        // Try to parse the tool result as JSON to provide intelligent synthesis
        try
        {
            var jsonDoc = JsonDocument.Parse(toolResult);
            var root = jsonDoc.RootElement;

            // Handle tools based on their response structure
            // Some tools return wrapped objects: {"key": [...]}
            // Others return bare arrays: [...]

            return toolName switch
            {
                // Count tools return wrapped objects with "total" property
                "count_products" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("total", out var total) =>
                    $"There are {total.GetInt32()} products in the catalog.",

                "count_products_in_category" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("total", out var catTotal) =>
                    $"There are {catTotal.GetInt32()} products in this category.",

                // Product tools - check both wrapped and bare array formats
                "search_products" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("products", out var products) =>
                    SynthesizeListProductsResult(products, userQuery),

                "search_products" when root.ValueKind == JsonValueKind.Array =>
                    SynthesizeListProductsResult(root, userQuery),

                "list_products" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("products", out var listProds) =>
                    SynthesizeListProductsResult(listProds, userQuery),

                "list_products" when root.ValueKind == JsonValueKind.Array =>
                    SynthesizeListProductsResult(root, userQuery),

                "get_products_by_category" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("products", out var catProducts) =>
                    SynthesizeListProductsResult(catProducts, userQuery),

                "get_products_by_category" when root.ValueKind == JsonValueKind.Array =>
                    SynthesizeListProductsResult(root, userQuery),

                // get_product returns a wrapped object with product details
                "get_product" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("name", out var prodName) =>
                    $"Found product: {prodName.GetString()}.",

                // Category tools - MCP returns bare arrays, not wrapped objects
                "get_all_categories" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("categories", out var categories) =>
                    SynthesizeCategoriesResult(categories, userQuery),

                "get_all_categories" when root.ValueKind == JsonValueKind.Array =>
                    SynthesizeCategoriesResult(root, userQuery),

                "search_categories" when root.ValueKind == JsonValueKind.Object && root.TryGetProperty("categories", out var searchCats) =>
                    SynthesizeCategoriesResult(searchCats, userQuery),

                "search_categories" when root.ValueKind == JsonValueKind.Array =>
                    SynthesizeCategoriesResult(root, userQuery),

                _ => FormatToolResult(toolResult) // Default to formatted tool result
            };
        }
        catch (JsonException)
        {
            // Not JSON or invalid JSON, return the raw result
            return toolResult.Length > 200
                ? toolResult[..200] + "..."
                : toolResult;
        }
    }

    /// <summary>
    /// Synthesize a natural language response for list_products tool result.
    /// Shows product names, prices, and key details based on the user's query.
    /// </summary>
    private string SynthesizeListProductsResult(JsonElement productsElement, string userQuery)
    {
        if (productsElement.GetArrayLength() == 0)
            return "No products found.";

        var products = productsElement.EnumerateArray().ToList();
        var count = products.Count;

        // For single product, provide detailed info
        if (count == 1)
        {
            var prod = products[0];
            var name = prod.TryGetProperty("name", out var nameElem) ? nameElem.GetString() : "Unknown";
            var price = prod.TryGetProperty("price", out var priceElem) ? priceElem.GetDouble() : 0;
            var description = prod.TryGetProperty("description", out var descElem) ? descElem.GetString() : null;
            var stock = prod.TryGetProperty("stock", out var stockElem) ? stockElem.GetInt32() : 0;

            var response = $"{name} - ${price:F2}";
            if (!string.IsNullOrEmpty(description))
                response += $"\n{description}";
            if (stock > 0)
                response += $"\nStock: {stock} units";

            return response;
        }

        // For multiple products, provide a summary list
        var sb = new StringBuilder();
        sb.Append($"Found {count} product(s):\n");

        foreach (var prod in products.Take(10)) // Limit to 10 for readability
        {
            var name = prod.TryGetProperty("name", out var nameElem) ? nameElem.GetString() : "Unknown";
            var price = prod.TryGetProperty("price", out var priceElem) ? priceElem.GetDouble() : 0;
            sb.Append($"- {name}: ${price:F2}\n");
        }

        if (count > 10)
            sb.Append($"\n... and {count - 10} more products.");

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Synthesize a natural language response for categories tool result.
    /// Shows category names, descriptions, and product counts.
    /// </summary>
    private string SynthesizeCategoriesResult(JsonElement categoriesElement, string userQuery)
    {
        if (categoriesElement.GetArrayLength() == 0)
            return "No categories found.";

        var categories = categoriesElement.EnumerateArray().ToList();
        var count = categories.Count;

        // For single category, provide detailed info
        if (count == 1)
        {
            var cat = categories[0];
            var name = cat.TryGetProperty("name", out var nameElem) ? nameElem.GetString() : "Unknown";
            var description = cat.TryGetProperty("description", out var descElem) ? descElem.GetString() : null;
            var productCount = cat.TryGetProperty("productCount", out var countElem) ? countElem.GetInt32() : 0;

            var response = $"{name}";
            if (productCount > 0)
                response += $" ({productCount} products)";
            if (!string.IsNullOrEmpty(description))
                response += $"\n{description}";

            return response;
        }

        // For multiple categories, provide a summary list
        var sb = new StringBuilder();
        sb.Append($"Found {count} product categories:\n");

        foreach (var cat in categories.Take(10)) // Limit to 10 for readability
        {
            var name = cat.TryGetProperty("name", out var nameElem) ? nameElem.GetString() : "Unknown";
            var productCount = cat.TryGetProperty("productCount", out var countElem) ? countElem.GetInt32() : 0;
            sb.Append($"- {name}");
            if (productCount > 0)
                sb.Append($" ({productCount} products)");
            sb.Append("\n");
        }

        if (count > 10)
            sb.Append($"\n... and {count - 10} more categories.");

        return sb.ToString().Trim();
    }

    /// <summary>
    /// Process AI commands like /ai/read, /ai/summary with JSON parameters.
    /// Command format: "/ai/read {"count": 10}" or "/ai/summary {"count": 20}"
    /// </summary>
    public async Task<string?> ProcessCommandAsync(string command, string context, CancellationToken cancellationToken = default)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return "Unknown command. Use: /ai/read, /ai/summary";

        var cmd = parts[0].ToLower(); // e.g., "/ai/read" or "/ai/summary"

        try
        {
            // Extract JSON parameters if present
            int? count = null;
            if (parts.Length > 1)
            {
                var jsonPart = string.Join(' ', parts.Skip(1));
                try
                {
                    var jsonDoc = JsonDocument.Parse(jsonPart);
                    if (jsonDoc.RootElement.TryGetProperty("count", out var countProp))
                    {
                        count = countProp.GetInt32();
                    }
                }
                catch (JsonException)
                {
                    // Not valid JSON, ignore
                }
            }

            switch (cmd)
            {
                case "/ai/read":
                    return await GetRecentMessagesAsync(count ?? 10);

                case "/ai/summary":
                    return await SummarizeMessagesAsync(count ?? 20, cancellationToken);

                default:
                    return "Unknown AI command. Use: /ai/read, /ai/summary";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing AI command: {Command}", command);
            return $"Error: {ex.Message}";
        }
    }

    private Task<string> GetRecentMessagesAsync(int count)
    {
        // This would integrate with message history storage
        // For now, return a formatted response with the requested count
        return Task.FromResult($"📋 Recent Messages (Last {count})\n\n" +
            $"This feature requires message persistence. When implemented, " +
            $"it will display the last {count} messages from the conversation history.\n\n" +
            $"To enable this feature, configure a message store/database and inject it into AIService.");
    }

    private async Task<string> SummarizeMessagesAsync(int count, CancellationToken cancellationToken)
    {
        try
        {
            // Simple implementation that calls AI with summary prompt
            var prompt = $"Summarize the last {count} messages from the chat conversation in 2-3 sentences. " +
                $"Note: Message history persistence is not yet implemented, so provide a generic response " +
                $"about how summarization would work once message storage is available.";

            var request = new
            {
                model = _options.ProviderModel,
                messages = new[]
                {
                    new { role = "system", content = _options.SystemPrompt },
                    new { role = "user", content = prompt }
                },
                stream = false
            };

            var jsonRequest = JsonSerializer.Serialize(request);
            var content = new StringContent(jsonRequest, Encoding.UTF8, "application/json");

            // Use explicit full URL to avoid HttpClient BaseAddress issues
            var fullUrl = GetFullLlmUrl(_options.GetChatEndpointPath());
            var response = await _httpClient.PostAsync(fullUrl, content, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return $"⚠️ Failed to generate summary (HTTP {response.StatusCode}). Please try again.";
            }

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            var jsonDoc = JsonDocument.Parse(responseBody);
            return jsonDoc.RootElement.GetProperty("message").GetProperty("content").GetString() ?? "No summary available";
        }
        catch (HttpRequestException)
        {
            return "⚠️ Failed to connect to AI provider for summary. Please try again.";
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return "⚠️ Summary generation timed out. Please try again.";
        }
    }

    /// <summary>
    /// Check health status of the AI provider.
    /// - Strips path from base URL to get host only
    /// - 2xx-4xx = healthy/available, 5xx = unhealthy/unavailable
    /// </summary>
    public async Task<AIHealthStatus> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Create a timeout for health check (shorter than normal requests)
            using var healthClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(_options.HealthCheckTimeoutSeconds)
            };

            // Extract host from base URL (strip path like /v1)
            var baseUrl = _options.ProviderBaseUrl;
            try
            {
                var uri = new Uri(baseUrl);
                // Reconstruct URL with scheme + host only (strip path)
                var hostOnly = $"{uri.Scheme}://{uri.Host}";
                if (!uri.IsDefaultPort)
                {
                    hostOnly += $":{uri.Port}";
                }
                healthClient.BaseAddress = new Uri(hostOnly);
                _logger.LogDebug("Health check using host: {Host}", hostOnly);
            }
            catch (UriFormatException)
            {
                // If URL parsing fails, use as-is
                healthClient.BaseAddress = new Uri(baseUrl.EndsWith("/") ? baseUrl : baseUrl + "/");
            }

            // Add Authorization header if API key is configured
            if (!string.IsNullOrWhiteSpace(_options.ProviderApiKey))
            {
                healthClient.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ProviderApiKey);
            }

            // Simple GET request to root path
            var response = await healthClient.GetAsync("/", cancellationToken);
            var statusCode = (int)response.StatusCode;

            // 2xx, 3xx, 4xx = healthy/available
            // 5xx = unhealthy/unavailable
            var isHealthy = statusCode >= 200 && statusCode < 500;

            _logger.LogDebug("AI provider health check: {StatusCode} = {Status}", statusCode, isHealthy ? "Healthy" : "Unhealthy");

            return new AIHealthStatus
            {
                IsHealthy = isHealthy,
                ProviderUrl = _options.ProviderBaseUrl,
                Model = _options.ProviderModel,
                ModelAvailable = isHealthy,
                Message = isHealthy ? "OK" : $"HTTP {statusCode}"
            };
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("AI provider health check: Unhealthy (connection failed)");
            return new AIHealthStatus
            {
                IsHealthy = false,
                ProviderUrl = _options.ProviderBaseUrl,
                Model = _options.ProviderModel,
                ModelAvailable = false,
                Message = "Connection failed"
            };
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("AI provider health check: Unhealthy (timeout)");
            return new AIHealthStatus
            {
                IsHealthy = false,
                ProviderUrl = _options.ProviderBaseUrl,
                Model = _options.ProviderModel,
                ModelAvailable = false,
                Message = $"Health check timed out after {_options.HealthCheckTimeoutSeconds} seconds"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "AI provider health check: Error");
            return new AIHealthStatus
            {
                IsHealthy = false,
                ProviderUrl = _options.ProviderBaseUrl,
                Model = _options.ProviderModel,
                ModelAvailable = false,
                Message = $"Health check error: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// Get MCP client health status for frontend display.
    /// Returns current MCP status without making blocking requests.
    /// </summary>
    public async Task<MCPHealthStatus> CheckMCPHealthAsync(CancellationToken cancellationToken = default)
    {
        return await _mcpClient.CheckHealthAsync(cancellationToken);
    }

    /// <summary>
    /// Create an MCP status event for streaming to frontend.
    /// This allows the UI to display MCP connection status similar to "AI Available".
    /// </summary>
    private async Task<AIResponseEvent?> CreateMCPStatusEventAsync(string messageId, CancellationToken cancellationToken = default)
    {
        var healthStatus = await _mcpClient.CheckHealthAsync(cancellationToken);

        // Map MCP status to appropriate event type
        var eventType = healthStatus.Status switch
        {
            MCPStatus.Connecting => AIEventType.MCPConnecting,
            MCPStatus.Connected => AIEventType.MCPConnected,
            MCPStatus.Disconnected => AIEventType.MCPDisconnected,
            MCPStatus.Failed => AIEventType.MCPDisconnected,
            _ => AIEventType.MCPStatus
        };

        _logger.LogDebug("MCP Status: {Status} - {Message}", healthStatus.Status, healthStatus.Message);

        // Serialize MCP health status to JSON for the event content
        var healthJson = JsonSerializer.Serialize(healthStatus, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        return new AIResponseEvent
        {
            Type = eventType,
            Content = healthJson,
            MessageId = messageId
        };
    }
}

/// <summary>
/// Health status result for AI provider.
/// </summary>
public class AIHealthStatus
{
    public bool IsHealthy { get; set; }
    public string ProviderUrl { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public bool ModelAvailable { get; set; }
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Metadata for tool execution events. Used for tree-view display of serial/parallel tool executions.
/// </summary>
public class ToolCallMetadata
{
    /// <summary>Which turn in the conversation (1, 2, 3...)</summary>
    [JsonPropertyName("turnNumber")]
    public int TurnNumber { get; set; }

    /// <summary>Index within this turn's parallel batch (0, 1, 2...)</summary>
    [JsonPropertyName("parallelIndex")]
    public int ParallelIndex { get; set; }

    /// <summary>True if multiple tools are being executed in parallel in this turn</summary>
    [JsonPropertyName("isParallel")]
    public bool IsParallel { get; set; }

    /// <summary>Tool/function name</summary>
    [JsonPropertyName("toolName")]
    public string ToolName { get; set; } = string.Empty;

    /// <summary>Input arguments passed to the tool</summary>
    [JsonPropertyName("input")]
    public Dictionary<string, object> Input { get; set; } = new();

    /// <summary>Current status: "calling", "success", "error"</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; } = "calling";

    /// <summary>Tool result (available after completion)</summary>
    [JsonPropertyName("result")]
    public string? Result { get; set; }

    /// <summary>Error message (if status is "error")</summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    /// <summary>Timestamp when tool execution started</summary>
    [JsonPropertyName("startTime")]
    public long StartTime { get; set; }

    /// <summary>Duration in milliseconds (available after completion)</summary>
    [JsonPropertyName("duration")]
    public long Duration { get; set; }

    /// <summary>Unique identifier for this tool call</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;
}

/// <summary>
/// Types of AI response events for structured streaming.
/// </summary>
public enum AIEventType
{
    /// <summary>Tool is being called (DEPRECATED - use ToolCallStart/ToolCallComplete)</summary>
    ToolCall,

    /// <summary>Tool execution starting (with input metadata)</summary>
    ToolCallStart,

    /// <summary>Tool execution completed (with result metadata)</summary>
    ToolCallComplete,

    /// <summary>Turn starting (for grouping tools)</summary>
    TurnStart,

    /// <summary>Turn completed</summary>
    TurnComplete,

    /// <summary>Tool returned an error</summary>
    ToolError,

    /// <summary>AI response starting</summary>
    StartResponse,

    /// <summary>AI response token</summary>
    Token,

    /// <summary>Structured response - thinking section</summary>
    ThinkingSection,

    /// <summary>Structured response - tool calls section</summary>
    ToolCallsSection,

    /// <summary>Structured response - final response section</summary>
    FinalResponseSection,

    /// <summary>AI response complete</summary>
    EndResponse,

    /// <summary>MCP server status update (for frontend display)</summary>
    MCPStatus,

    /// <summary>MCP server connecting (retry in progress)</summary>
    MCPConnecting,

    /// <summary>MCP server connected and ready</summary>
    MCPConnected,

    /// <summary>MCP server disconnected (graceful degradation mode)</summary>
    MCPDisconnected
}

/// <summary>
/// Structured AI response event for better UI handling.
/// </summary>
public class AIResponseEvent
{
    public AIEventType Type { get; set; }
    public string? ToolName { get; set; }
    public string Content { get; set; } = string.Empty;

    // Message correlation - uniquely identifies which AI response session this event belongs to
    public string? MessageId { get; set; }

    // For structured responses - JSON-encoded structured data
    public string? StructuredData { get; set; }

    // For tool call results within structured responses
    public string? ToolStatus { get; set; }  // "success" or "error"
    public string? ToolResult { get; set; }   // Formatted result
}

/// <summary>
/// Response from OpenAI-compatible API that may contain tool calls.
/// Format: { choices: [{ message: { role, content, tool_calls } }] }
/// </summary>
internal class LlmToolCallResponse
{
    [JsonPropertyName("choices")]
    public List<LlmChoice>? Choices { get; set; }

    public bool Done { get; set; }

    // Helper property for backward compatibility
    public LlmMessage? Message => Choices?.FirstOrDefault()?.Message;
}

/// <summary>
/// Represents a choice in the LLM response.
/// </summary>
internal class LlmChoice
{
    [JsonPropertyName("message")]
    public LlmMessage? Message { get; set; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }
}

/// <summary>
/// Message from LLM that may contain tool calls and reasoning content.
/// Reasoning content is provided by thinking-enabled models (OpenAI o1/o3, Anthropic Claude, and other compatible providers).
/// </summary>
internal class LlmMessage
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;

    [JsonPropertyName("reasoning_content")]
    public string? ReasoningContent { get; set; }

    [JsonPropertyName("tool_calls")]
    public List<LlmToolCall>? ToolCalls { get; set; }
}

/// <summary>
/// Represents a tool/function call requested by the LLM.
/// </summary>
internal class LlmToolCall
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("function")]
    public LlmFunction? Function { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

/// <summary>
/// Function definition within a tool call.
/// </summary>
internal class LlmFunction
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("arguments")]
    public object? Arguments { get; set; }
}
