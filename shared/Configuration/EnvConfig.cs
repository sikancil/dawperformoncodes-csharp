/**
 * EnvConfig - Centralized Environment Configuration Management for C#
 *
 * Pattern based on vuejs_expressjs BackendConfig reference implementation.
 *
 * Features:
 * - Proper priority chain (System ENV → .env files → schema defaults)
 * - Type coercion and validation
 * - Secret awareness
 * - Fail-fast validation
 *
 * Usage:
 *   EnvConfig.Initialize();
 *   string apiKey = EnvConfig.GetRequired("AI__PROVIDER_API_KEY");
 *   int port = EnvConfig.GetInt("Kestrel__Endpoints__Http__Port", 5000);
 *   bool debug = EnvConfig.GetBool("DEBUG_MODE");
 *
 * @module shared.Configuration.EnvConfig
 */

using System.Collections;
using System.Diagnostics;

namespace shared.Configuration;

/// <summary>
/// Configuration variable definition schema
/// </summary>
public class ConfigVariable
{
    /// <summary>Variable type</summary>
    public Type Type { get; set; } = typeof(string);

    /// <summary>Default value</summary>
    public object? Default { get; set; }

    /// <summary>Is required</summary>
    public bool Required { get; set; }

    /// <summary>Is secret (don't log)</summary>
    public bool Secret { get; set; }

    /// <summary>Custom validation function</summary>
    public Func<object?, bool>? Validate { get; set; }

    /// <summary>Custom coercion function</summary>
    public Func<string?, object?>? Coerce { get; set; }

    /// <summary>Allowed values (for enums)</summary>
    public string[]? AllowedValues { get; set; }
}

/// <summary>
/// Centralized environment configuration manager
/// </summary>
public static class EnvConfig
{
    private static readonly Dictionary<string, ConfigVariable> _schema = new();
    private static readonly Dictionary<string, object?> _values = new();
    private static readonly List<string> _loadWarnings = new();
    private static bool _initialized = false;
    private static string? _detectedEnvironment;

    /// <summary>
    /// Get detected environment name
    /// </summary>
    public static string Environment => _detectedEnvironment ?? "Development";

    /// <summary>
    /// Get load warnings
    /// </summary>
    public static IReadOnlyList<string> Warnings => _loadWarnings.AsReadOnly();

    /// <summary>
    /// Check if running in production
    /// </summary>
    public static bool IsProduction => Environment == "Production";

    /// <summary>
    /// Check if running in development
    /// </summary>
    public static bool IsDevelopment => Environment == "Development";

    // ==========================================================================
    // SCHEMA REGISTRATION
    // ==========================================================================

    /// <summary>
    /// Define a configuration variable in the schema
    /// </summary>
    public static void Define(string key, ConfigVariable definition)
    {
        _schema[key] = definition;
    }

    /// <summary>
    /// Define multiple configuration variables
    /// </summary>
    public static void DefineMany(Dictionary<string, ConfigVariable> definitions)
    {
        foreach (var kvp in definitions)
        {
            _schema[kvp.Key] = kvp.Value;
        }
    }

    // ==========================================================================
    // INITIALIZATION
    // ==========================================================================

    /// <summary>
    /// Initialize configuration from environment variables
    /// Must be called before any Get methods
    /// </summary>
    public static void Initialize(string? basePath = null, bool validateOnLoad = true, bool verbose = false)
    {
        if (_initialized)
        {
            if (verbose) Console.WriteLine("[EnvConfig] Already initialized, skipping.");
            return;
        }

        var sw = Stopwatch.StartNew();

        // Detect environment
        _detectedEnvironment = DetectEnvironment();

        if (verbose)
        {
            Console.WriteLine($"[EnvConfig] Initializing (Environment: {_detectedEnvironment})");
            Console.WriteLine($"[EnvConfig] Base path: {basePath ?? Directory.GetCurrentDirectory()}");
        }

        // Load all values from System Environment (DotNetEnv already loaded .env files)
        LoadFromSystemEnvironment();

        // Apply schema defaults for missing values
        ApplyDefaults();

        // Validate configuration
        if (validateOnLoad)
        {
            ValidateAll(verbose);
        }

        _initialized = true;

        if (verbose)
        {
            Console.WriteLine($"[EnvConfig] Initialized in {sw.ElapsedMilliseconds}ms");
            Console.WriteLine($"[EnvConfig] Total variables: {_values.Count}");
        }
    }

    /// <summary>
    /// Detect the current environment
    /// </summary>
    private static string DetectEnvironment()
    {
        // Check ASPNETCORE_ENVIRONMENT first
        var env = System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (!string.IsNullOrEmpty(env))
        {
            return env.CapitalizeFirst(); // Production, Development, Staging
        }

        // Check NODE_ENV for compatibility
        env = System.Environment.GetEnvironmentVariable("NODE_ENV");
        if (!string.IsNullOrEmpty(env))
        {
            return env.CapitalizeFirst();
        }

        // Check ENVIRONMENT
        env = System.Environment.GetEnvironmentVariable("ENVIRONMENT");
        if (!string.IsNullOrEmpty(env))
        {
            return env.CapitalizeFirst();
        }

        return "Development"; // Default
    }

    /// <summary>
    /// Load configuration values from System Environment
    /// DotNetEnv already loaded .env files into System Environment
    /// </summary>
    private static void LoadFromSystemEnvironment()
    {
        foreach (var key in _schema.Keys)
        {
            var value = System.Environment.GetEnvironmentVariable(key);
            if (value != null)
            {
                _values[key] = value;
            }
        }
    }

    /// <summary>
    /// Apply default values from schema for missing variables
    /// </summary>
    private static void ApplyDefaults()
    {
        foreach (var kvp in _schema)
        {
            if (!_values.ContainsKey(kvp.Key) && kvp.Value.Default != null)
            {
                _values[kvp.Key] = kvp.Value.Default;
            }
        }
    }

    /// <summary>
    /// Validate all configuration values
    /// </summary>
    private static void ValidateAll(bool verbose)
    {
        var errors = new List<string>();

        foreach (var kvp in _schema)
        {
            var key = kvp.Key;
            var def = kvp.Value;
            var value = _values.ContainsKey(key) ? _values[key] : null;

            // Check required
            if (def.Required && (value == null || value == DBNull.Value || (value is string s && string.IsNullOrEmpty(s))))
            {
                errors.Add($"Required variable \"{key}\" is missing or empty");
                continue;
            }

            // Skip validation if value is null
            if (value == null || value == DBNull.Value)
            {
                continue;
            }

            // Type coercion
            try
            {
                _values[key] = CoerceType(value, def);
            }
            catch (Exception ex)
            {
                errors.Add($"Variable \"{key}\": {ex.Message}");
                continue;
            }

            // Custom validation
            if (def.Validate != null)
            {
                try
                {
                    if (!def.Validate(_values[key]))
                    {
                        errors.Add($"Variable \"{key}\" failed custom validation");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"Variable \"{key}\" validation error: {ex.Message}");
                }
            }

            // Enum validation
            if (def.AllowedValues != null && def.AllowedValues.Length > 0)
            {
                var strValue = _values[key]?.ToString();
                if (strValue != null && !def.AllowedValues.Contains(strValue))
                {
                    _loadWarnings.Add(
                        $"Variable \"{key}\"=\"{strValue}\" is not allowed. " +
                        $"Allowed: {string.Join(", ", def.AllowedValues)}"
                    );
                }
            }
        }

        // Log warnings
        if (_loadWarnings.Count > 0 && verbose)
        {
            Console.WriteLine("[EnvConfig] Warnings:");
            foreach (var warning in _loadWarnings)
            {
                Console.WriteLine($"  - {warning}");
            }
        }

        // Throw if errors
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Configuration validation failed:\n  - {string.Join("\n  - ", errors)}"
            );
        }
    }

    /// <summary>
    /// Coerce a value to the specified type
    /// </summary>
    private static object? CoerceType(object? value, ConfigVariable def)
    {
        // Use custom coercion if provided
        if (def.Coerce != null && value is string strValue)
        {
            return def.Coerce(strValue);
        }

        // Handle null
        if (value == null || value == DBNull.Value)
        {
            return def.Default;
        }

        // Empty string
        if (value is string s && string.IsNullOrEmpty(s))
        {
            return def.Default;
        }

        // Target type
        var targetType = def.Type;

        // If already correct type, return as-is
        if (value.GetType() == targetType)
        {
            return value;
        }

        // Type coercion
        try
        {
            var str = value.ToString() ?? string.Empty;

            if (targetType == typeof(string))
            {
                return str;
            }

            if (targetType == typeof(int) || targetType == typeof(int?))
            {
                if (int.TryParse(str, out var i)) return i;
                if (double.TryParse(str, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return (int)d;
                return def.Default;
            }

            if (targetType == typeof(double) || targetType == typeof(double?))
            {
                if (double.TryParse(str, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
                return def.Default;
            }

            if (targetType == typeof(bool) || targetType == typeof(bool?))
            {
                if (bool.TryParse(str, out var b)) return b;
                if (str.Equals("true", StringComparison.OrdinalIgnoreCase) || str == "1") return true;
                if (str.Equals("false", StringComparison.OrdinalIgnoreCase) || str == "0") return false;
                return def.Default;
            }

            if (targetType == typeof(string[]))
            {
                return str.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to coerce value to {targetType.Name}: {ex.Message}", ex);
        }

        // Return as-is if no coercion matched
        return value;
    }

    // ==========================================================================
    // PUBLIC ACCESSOR METHODS
    // ==========================================================================

    /// <summary>
    /// Get a configuration value with default fallback
    /// </summary>
    public static T? Get<T>(string key, T? defaultValue = default)
    {
        EnsureInitialized();

        if (_values.TryGetValue(key, out var value))
        {
            if (value == null) return defaultValue;
            if (value is T typed) return typed;

            // Try to convert
            try
            {
                return (T?)Convert.ChangeType(value, typeof(T));
            }
            catch
            {
                return defaultValue;
            }
        }

        return defaultValue;
    }

    /// <summary>
    /// Get a string configuration value
    /// </summary>
    public static string GetString(string key, string defaultValue = "")
    {
        return Get<string>(key, defaultValue) ?? defaultValue;
    }

    /// <summary>
    /// Get an integer configuration value
    /// </summary>
    public static int GetInt(string key, int defaultValue = 0)
    {
        return Get<int>(key, defaultValue);
    }

    /// <summary>
    /// Get a double configuration value
    /// </summary>
    public static double GetDouble(string key, double defaultValue = 0.0)
    {
        return Get<double>(key, defaultValue);
    }

    /// <summary>
    /// Get a boolean configuration value
    /// </summary>
    public static bool GetBool(string key, bool defaultValue = false)
    {
        return Get<bool>(key, defaultValue);
    }

    /// <summary>
    /// Get a string array configuration value
    /// </summary>
    public static string[] GetStringArray(string key, string[] defaultValue = null!)
    {
        return Get<string[]>(key, defaultValue) ?? defaultValue ?? Array.Empty<string>();
    }

    /// <summary>
    /// Get a required configuration value
    /// Throws if not defined or empty
    /// </summary>
    public static T GetRequired<T>(string key)
    {
        EnsureInitialized();

        if (!_values.TryGetValue(key, out var value) || value == null || (value is string s && string.IsNullOrEmpty(s)))
        {
            throw new InvalidOperationException($"Required configuration \"{key}\" is not defined");
        }

        if (value is T typed)
        {
            return typed;
        }

        try
        {
            return (T)Convert.ChangeType(value, typeof(T))!;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Required configuration \"{key}\" cannot be converted to {typeof(T).Name}", ex);
        }
    }

    /// <summary>
    /// Get a required string configuration value
    /// </summary>
    public static string GetRequiredString(string key)
    {
        return GetRequired<string>(key);
    }

    /// <summary>
    /// Check if a configuration value exists
    /// </summary>
    public static bool Exists(string key)
    {
        EnsureInitialized();
        return _values.ContainsKey(key) && _values[key] != null;
    }

    /// <summary>
    /// Get all configuration values (use with caution - may contain secrets)
    /// </summary>
    public static IReadOnlyDictionary<string, object?> GetAll()
    {
        EnsureInitialized();
        return _values.AsReadOnly();
    }

    /// <summary>
    /// Get non-secret configuration values (safe for logging)
    /// </summary>
    public static IReadOnlyDictionary<string, object?> GetPublicConfig()
    {
        EnsureInitialized();
        var publicConfig = new Dictionary<string, object?>();

        foreach (var kvp in _values)
        {
            if (_schema.ContainsKey(kvp.Key) && _schema[kvp.Key].Secret)
            {
                publicConfig[kvp.Key] = "***REDACTED***";
            }
            else
            {
                publicConfig[kvp.Key] = kvp.Value;
            }
        }

        return publicConfig.AsReadOnly();
    }

    // ==========================================================================
    // PRIVATE HELPERS
    // ==========================================================================

    private static void EnsureInitialized()
    {
        if (!_initialized)
        {
            throw new InvalidOperationException("EnvConfig not initialized. Call EnvConfig.Initialize() first.");
        }
    }
}

/// <summary>
/// String extension methods
/// </summary>
internal static class StringExtensions
{
    public static string CapitalizeFirst(this string input)
    {
        if (string.IsNullOrEmpty(input)) return input;
        return char.ToUpper(input[0]) + input.Substring(1).ToLower();
    }
}
