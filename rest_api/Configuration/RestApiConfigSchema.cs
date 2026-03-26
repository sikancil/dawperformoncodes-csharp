/**
 * REST API Configuration Schema
 *
 * Defines all configuration variables for the REST API service.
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
 * @module rest_api.Configuration.RestApiConfigSchema
 */

using shared.Configuration;

namespace rest_api.Configuration;

/// <summary>
/// REST API Service Configuration Schema
/// </summary>
public static class RestApiConfigSchema
{
    /// <summary>
    /// Get all schema definitions
    /// </summary>
    public static Dictionary<string, ConfigVariable> GetAll()
    {
        return new Dictionary<string, ConfigVariable>
        {
            // ==========================================================================
            // DATABASE CONFIGURATION
            // ==========================================================================

            {
                "Database__ConnectionString",
                new ConfigVariable
                {
                    Type = typeof(string),
                    Default = "Data Source=./Database/data/restapi.db",
                    Required = false,
                    Secret = false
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
                    Default = "http://localhost:15000",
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
