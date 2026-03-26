using System.Text.Json;

namespace rest_api.MCP;

/// <summary>
/// Helper class for providing Zod-like validation error messages.
/// Returns structured, readable error messages for input validation.
/// </summary>
public static class ValidationHelper
{
    /// <summary>
    /// Create a validation error response in a structured format.
    /// </summary>
    public static string ValidationError(string field, string message, string? receivedValue = null)
    {
        var errorObj = new
        {
            success = false,
            error = new
            {
                field,
                message,
                received = receivedValue ?? "(not provided)"
            }
        };
        return JsonSerializer.Serialize(errorObj, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Create a validation error for multiple fields.
    /// </summary>
    public static string MultipleValidationErrors(Dictionary<string, string> errors)
    {
        var errorObj = new
        {
            success = false,
            errors = errors.Select(kv => new
            {
                field = kv.Key,
                message = kv.Value
            })
        };
        return JsonSerializer.Serialize(errorObj, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>
    /// Validate a required string field.
    /// </summary>
    public static string? ValidateRequired(string value, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (string.IsNullOrWhiteSpace(value))
        {
            return ValidationError(fieldName, $"{displayName} is required", value);
        }
        return null;
    }

    /// <summary>
    /// Validate a positive number (greater than 0).
    /// </summary>
    public static string? ValidatePositive(decimal value, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (value <= 0)
        {
            return ValidationError(fieldName, $"{displayName} must be greater than 0", value.ToString());
        }
        return null;
    }

    /// <summary>
    /// Validate a non-negative number (0 or greater).
    /// </summary>
    public static string? ValidateNonNegative(int value, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (value < 0)
        {
            return ValidationError(fieldName, $"{displayName} cannot be negative", value.ToString());
        }
        return null;
    }

    /// <summary>
    /// Validate a GUID format.
    /// </summary>
    public static string? ValidateGuid(string value, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (!Guid.TryParse(value, out var _))
        {
            return ValidationError(fieldName, $"{displayName} must be a valid GUID (format: xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx)", value);
        }
        return null;
    }

    /// <summary>
    /// Validate a value is within a range.
    /// </summary>
    public static string? ValidateRange(int value, int min, int max, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (value < min || value > max)
        {
            return ValidationError(fieldName, $"{displayName} must be between {min} and {max}", value.ToString());
        }
        return null;
    }

    /// <summary>
    /// Validate a value is one of the allowed values.
    /// </summary>
    public static string? ValidateEnum(string value, string[] allowedValues, string fieldName, string? displayName = null)
    {
        displayName ??= fieldName;
        if (!allowedValues.Contains(value, StringComparer.OrdinalIgnoreCase))
        {
            return ValidationError(fieldName,
                $"{displayName} must be one of: {string.Join(", ", allowedValues)}",
                value);
        }
        return null;
    }

    /// <summary>
    /// Create a success response wrapper.
    /// </summary>
    public static string SuccessResponse(object data)
    {
        var responseObj = new
        {
            success = true,
            data
        };
        return JsonSerializer.Serialize(responseObj, new JsonSerializerOptions { WriteIndented = true });
    }
}
