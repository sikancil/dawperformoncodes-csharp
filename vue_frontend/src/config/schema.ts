/**
 * Frontend Configuration Schema (Vite Build-Time)
 *
 * Defines all VITE_ prefixed configuration variables for the DAW Perform On-Codes frontend.
 * These variables are embedded into the bundle at build time.
 *
 * ⚠️ SECURITY WARNING: NEVER put secrets in frontend config!
 * Everything in this file becomes PUBLIC in the browser bundle.
 *
 * Schema Definition Format:
 *   - type: Data type (string, number, boolean, enum)
 *   - default: Default value (used if variable not set)
 *   - required: Whether variable must be defined
 *   - validate: Custom validation function
 *   - values: Allowed values (for enum type)
 *
 * @module src/config/schema
 */

// ============================================================================
// TYPE DEFINITIONS
// ============================================================================

/**
 * Supported schema types for configuration values
 */
type SchemaType = 'string' | 'number' | 'boolean' | 'array' | 'object' | 'json' | 'enum'

/**
 * Schema definition for a single configuration variable
 */
interface SchemaDefinition {
  /** Data type of the configuration value */
  type: SchemaType
  /** Default value if not set */
  default: unknown
  /** Whether the variable is required */
  required: boolean
  /** Optional custom validation function */
  validate?: (value: unknown) => boolean
  /** Allowed values (for enum type) */
  values?: unknown[]
}

/**
 * Schema for all frontend configuration variables
 */
interface FrontendSchema {
  [key: string]: SchemaDefinition
}

// ============================================================================
// SCHEMA DEFINITION
// ============================================================================

export const frontendSchema: FrontendSchema = {
  // ==========================================================================
  // APPLICATION INFO
  // ==========================================================================

  /**
   * Application title
   */
  VITE_APP_TITLE: {
    type: 'string',
    default: 'DAW Perform On-Codes C#',
    required: false
  },

  /**
   * Application description
   */
  VITE_APP_DESCRIPTION: {
    type: 'string',
    default: 'DAW Perform On-Codes C# Frontend Application',
    required: false
  },

  // ==========================================================================
  // API CONFIGURATION
  // ==========================================================================

  /**
   * Backend API URL
   * Empty string means same-origin (use relative paths)
   * Full URL for cross-origin deployment
   *
   * Examples:
   * - '' (empty) → Same-origin (recommended for unified deployment)
   * - 'http://127.0.0.1:15000' → Local development
   * - 'https://api.dawperformoncodes.com' → Production backend
   */
  VITE_API_URL: {
    type: 'string',
    default: '',
    required: false,
    validate: (value: unknown): boolean => {
      if (typeof value !== 'string') return false
      if (value === '') return true  // Empty is OK (same-origin)
      try {
        new URL(value)  // Must be valid URL if not empty
        return true
      } catch {
        return false
      }
    }
  },

  /**
   * WebSocket Hub URL
   * Empty string means same-origin
   */
  VITE_HUB_URL: {
    type: 'string',
    default: '',
    required: false,
    validate: (value: unknown): boolean => {
      if (typeof value !== 'string') return false
      if (value === '') return true
      try {
        new URL(value)
        return true
      } catch {
        return false
      }
    }
  },

  // ==========================================================================
  // CORS & SECURITY
  // ==========================================================================

  /**
   * CORS credentials mode
   * - 'include': Send cookies for cross-origin requests
   * - 'same-origin': Only send cookies for same-origin
   * - 'omit': Don't send cookies
   */
  VITE_WITH_CREDENTIALS: {
    type: 'enum',
    values: ['include', 'same-origin', 'omit'],
    default: 'same-origin',
    required: false
  },

  // ==========================================================================
  // ROUTING & NAVIGATION
  // ==========================================================================

  /**
   * Base path for the application
   */
  VITE_BASE_PATH: {
    type: 'string',
    default: '/',
    required: false
  },

  /**
   * Idle timeout in seconds (0 = disabled)
   */
  VITE_IDLE_TIMEOUT_SECONDS: {
    type: 'number',
    default: 300,
    required: false,
    validate: (value: unknown): boolean => typeof value === 'number' && value >= 0
  },

  // ==========================================================================
  // FEATURE FLAGS
  // ==========================================================================

  /**
   * Enable debug mode in development
   */
  VITE_DEBUG_MODE: {
    type: 'boolean',
    default: false,
    required: false
  },

  /**
   * Enable verbose logging
   */
  VITE_VERBOSE_LOGGING: {
    type: 'boolean',
    default: false,
    required: false
  }
}

export default frontendSchema
