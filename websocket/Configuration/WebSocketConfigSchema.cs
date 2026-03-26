/**
 * WebSocket Configuration Schema
 *
 * Defines all configuration variables for the WebSocket AI service.
 *
 * Schema Definition Format:
 *   - Type: Data type (string, int, double, bool, string[])
 *   - Default: Default value (used if variable not set)
 *   - Required: Whether variable must be defined
 *   - Secret: Whether variable contains sensitive data
 *   - Validate: Custom validation function
 *   - Coerce: Custom coercion function
 *   - AllowedValues: Allowed values (for enums)
 *
 * @module websocket.Configuration.WebSocketConfigSchema
 */

using shared.Configuration;
using websocket.AI;

namespace websocket.Configuration;

/// <summary>
/// WebSocket AI Service Configuration Schema
/// </summary>
public static class WebSocketConfigSchema
{
    /// <summary>
    /// Get all schema definitions
    /// </summary>
    public static Dictionary<string, ConfigVariable> GetAll()
    {
        return new Dictionary<string, ConfigVariable>
        {
            // ==========================================================================
            // AI/LLM PROVIDER CONFIGURATION
            // ==========================================================================

            {
                "AI__ProviderBaseUrl",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "https://api.openai.com/v1",
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        // Allow any non-empty string - flexibility for different providers
                        if (value is string str && string.IsNullOrEmpty(str))
                            return false;
                        // If not empty, verify it's a valid URL
                        if (value is string url)
                            return Uri.TryCreate(url, UriKind.Absolute, out _);
                        return true;
                    }
                }
            },

            {
                "AI__ProviderApiKey",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "",
                    Required = false,  // Not required for local Ollama
                    Secret = true,
                    Validate = (value) =>
                    {
                        // Allow any string (empty or non-empty) - flexibility for different providers
                        // Empty for local providers like Ollama
                        // Non-empty for cloud providers (any format accepted)
                        return value is string; // Any string value is valid
                    }
                }
            },

            {
                "AI__ProviderModel",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "gpt-4o",
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        // Allow any non-empty string - flexibility for different providers
                        return value is string str && !string.IsNullOrEmpty(str);
                    }
                }
            },

            {
                "AI__ProviderTemperature",
                new ConfigVariable
                {
                    Type = typeof(double),
                    Default = 0.7,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is double d) return d >= 0.0 && d <= 2.0;
                        return false;
                    }
                }
            },

            {
                "AI__MaxTokens",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = 32000,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is int i) return i > 0 && i <= 32000;
                        return false;
                    }
                }
            },

            {
                "AI__RequestTimeoutSeconds",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = 900,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is int i) return i > 0 && i <= 3600;
                        return false;
                    }
                }
            },

            {
                "AI__HealthCheckTimeoutSeconds",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = 5,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is int i) return i > 0 && i <= 60;
                        return false;
                    }
                }
            },

            {
                "AI__MaxRetryAttempts",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = 3,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is int i) return i >= 0 && i <= 10;
                        return false;
                    }
                }
            },

            {
                "AI__CircuitBreakDurationSeconds",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = 30,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is int i) return i >= 0 && i <= 300;
                        return false;
                    }
                }
            },

            // ==========================================================================
            // AI PROVIDER BEHAVIOR OVERRIDES (Advanced Configuration)
            // ==========================================================================
            // Optional overrides for fine-tuning provider behavior.
            // Most users can leave these unset for automatic behavior.
            // ==========================================================================

            {
                "AI__ProviderType",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = null,
                    Required = false,
                    Secret = false,
                    AllowedValues = new[] { "Auto", "OpenAI", "OpenAICompatible", "Local", "SpecializedFormat", "Anthropic" },
                    Validate = (value) =>
                    {
                        // Allow null (auto-detect) or valid enum values
                        if (value == null) return true;
                        if (value is string str && string.IsNullOrEmpty(str)) return true;
                        if (value is string s && Enum.IsDefined(typeof(AIProviderType), s)) return true;
                        return false;
                    }
                }
            },

            {
                "AI__ChatEndpointPath",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = null,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        // Allow null (auto-detect) or non-empty string starting with /
                        if (value == null) return true;
                        if (value is string str && string.IsNullOrEmpty(str)) return true;
                        if (value is string path && path.StartsWith("/")) return true;
                        return false;
                    }
                }
            },

            {
                "AI__RequiresEmptyContentWithTools",
                new ConfigVariable
                {
                    Type = typeof(bool),
                    Default = null,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        // Allow null (use provider default) or bool
                        return value == null || value is bool;
                    }
                }
            },

            {
                "AI__MaxToolResultLength",
                new ConfigVariable
                {
                    Type = typeof(int),
                    Default = null,
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        // Allow null (use provider default) or positive int
                        if (value == null) return true;
                        if (value is int i && i > 0 && i <= 500000) return true;
                        return false;
                    }
                }
            },

            // ==========================================================================
            // MCP (Model Context Protocol) CONFIGURATION
            // ==========================================================================

            {
                "MCP__ServerUrl",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "http://localhost:15000",
                    Required = false,
                    Secret = false,
                    Validate = (value) =>
                    {
                        if (value is string str && !string.IsNullOrEmpty(str))
                        {
                            return Uri.TryCreate(str, UriKind.Absolute, out _);
                        }
                        return true;
                    }
                }
            },

            // ==========================================================================
            // SERVER CONFIGURATION
            // ==========================================================================

            {
                "Kestrel__Endpoints__Http__Url",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "http://0.0.0.0:15100",
                    Required = false,
                    Secret = false
                }
            },

            // ==========================================================================
            // LOGGING CONFIGURATION
            // ==========================================================================

            {
                "LOG_LEVEL",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "Information",
                    Required = false,
                    Secret = false,
                    AllowedValues = new[] { "Trace", "Debug", "Information", "Warning", "Error", "Critical", "None" }
                }
            },

            {
                "DEBUG_MODE",
                new ConfigVariable
                {
                    Type = typeof(bool),
                    Default = false,
                    Required = false,
                    Secret = false
                }
            }
        };
    }
}
