/**
 * Vite Environment Configuration Plugin
 *
 * Vite plugin that loads environment configuration at build time.
 * Matches vuejs_expressjs reference implementation pattern.
 *
 * Features:
 * - System ENV override support during build
 * - .env file loading with proper priority
 * - Type coercion and validation
 * - Automatic VITE_ prefix validation
 * - TypeScript definitions generation
 *
 * Priority Chain:
 *   System ENV → .env.{mode} → .env → schema defaults
 *
 * @see ../vuejs_expressjs/frontend/common/vite/plugin-env-config.mjs
 */

import path from 'path'
import fs from 'fs'
import type { Plugin } from 'vite'

// ============================================================================
// TYPE DEFINITIONS
// ============================================================================

/**
 * Supported schema types for configuration values
 */
type SchemaType = 'string' | 'number' | 'boolean' | 'array' | 'object' | 'json' | 'enum'

/**
 * Coerced value type union
 */
type CoercedValue = string | number | boolean | string[] | Record<string, unknown> | null | undefined | unknown

/**
 * Schema definition for a single configuration variable
 */
interface SchemaDefinition<T = CoercedValue, SchemaT extends SchemaType = SchemaType> {
  /** Data type of the configuration value */
  type: SchemaT
  /** Default value if not set */
  default: T
  /** Whether the variable is required */
  required: boolean
  /** Optional custom validation function */
  validate?: (value: T) => boolean
  /** Allowed values (for enum type) */
  values?: T[]
}

/**
 * Schema for all configuration variables
 */
interface Schema {
  [key: string]: SchemaDefinition
}

/**
 * Environment variable source
 */
interface EnvSource {
  /** Source name (for debugging) */
  name: string
  /** Parsed environment data */
  data: Record<string, string>
}

/**
 * Plugin options
 */
interface EnvConfigPluginOptions {
  /** Enable strict mode (throw errors on validation failures) */
  strictMode?: boolean
  /** Enable verbose logging */
  verbose?: boolean
  /** Override detected mode */
  mode?: string | null
}

/**
 * Vite config hook parameters
 */
interface ViteConfigContext {
  command: 'build' | 'serve'
  mode: string
}

// ============================================================================
// TYPE COERCION
// ============================================================================

/**
 * Coerce a value to the specified type
 */
function coerceType(value: unknown, type: SchemaType, def: CoercedValue = undefined): CoercedValue {
  if (value === undefined || value === null || value === '') {
    return def
  }

  switch (type) {
    case 'number':
      const num = Number(value)
      return isNaN(num) ? def : num

    case 'boolean':
      if (typeof value === 'boolean') return value
      if (value === 'true' || value === '1' || value === 1) return true
      if (value === 'false' || value === '0' || value === 0) return false
      return def

    case 'array':
      if (Array.isArray(value)) return value
      if (typeof value === 'string') {
        return value.split(',').map((v: string): string => v.trim()).filter(Boolean)
      }
      return def

    case 'object':
    case 'json':
      if (typeof value === 'object' && !Array.isArray(value)) return value as Record<string, unknown>
      if (typeof value === 'string') {
        try {
          return JSON.parse(value)
        } catch {
          return def
        }
      }
      return def

    case 'enum':
      return value as CoercedValue // Validation happens separately

    case 'string':
    default:
      return String(value)
  }
}

/**
 * Load dotenv file helper
 */
function loadDotenv(filename: string, verbose: boolean = false): Record<string, string> {
  const fullPath = path.resolve(process.cwd(), filename)

  try {
    if (!fs.existsSync(fullPath)) {
      if (verbose) console.log(`[FrontendConfig] File not found: ${filename}`)
      return {}
    }

    // Read and parse manually to avoid process.env side effects
    const content = fs.readFileSync(fullPath, 'utf-8')
    const parsed: Record<string, string> = {}

    for (const line of content.split('\n')) {
      const trimmed = line.trim()
      // Skip comments and empty lines
      if (!trimmed || trimmed.startsWith('#')) {
        continue
      }

      // Parse KEY=VALUE
      const match = trimmed.match(/^([^=]+)=(.*)$/)
      if (match) {
        const [, key, value] = match
        // Remove quotes if present
        const cleanValue = value.replace(/^["']|["']$/g, '')
        parsed[key] = cleanValue
      }
    }

    if (verbose && Object.keys(parsed).length > 0) {
      console.log(`[FrontendConfig] Loaded: ${filename} (${Object.keys(parsed).length} variables)`)
    }

    return parsed
  } catch (e) {
    const error = e as Error
    console.warn(`[FrontendConfig] Warning loading ${filename}:`, error.message)
    return {}
  }
}

/**
 * Get only VITE_ prefixed environment variables from system
 */
function getViteEnvVars(): Record<string, string> {
  const viteVars: Record<string, string> = {}
  for (const [key, value] of Object.entries(process.env)) {
    if (key.startsWith('VITE_') && value !== undefined) {
      viteVars[key] = value
    }
  }
  return viteVars
}

/**
 * Merge dotenv file data
 */
function mergeDotenv(sources: EnvSource[]): Record<string, string> {
  // Reverse merge (last wins)
  return [...sources].reverse().reduce<Record<string, string>>((acc, source) => ({
    ...acc,
    ...source.data
  }), {})
}

/**
 * Merge all sources with priority
 */
function mergeSources(sources: EnvSource[]): Record<string, string> {
  // Higher priority sources override lower priority
  return [...sources].reverse().reduce<Record<string, string>>((acc, source) => ({
    ...acc,
    ...source.data
  }), {})
}

/**
 * Validate configuration against schema
 */
function validateConfig(
  env: Record<string, string>,
  schema: Schema,
  strictMode: boolean = false
): Record<string, CoercedValue> {
  const validated: Record<string, CoercedValue> = {}
  const warnings: string[] = []

  for (const [key, def] of Object.entries(schema)) {
    const value = env[key]

    // Check required
    if (def.required && (value === undefined || value === null || value === '')) {
      const msg = `Required variable "${key}" is missing or empty`
      if (strictMode) {
        throw new Error(msg)
      } else {
        warnings.push(msg)
      }
      validated[key] = def.default
      continue
    }

    // Skip validation if value is undefined
    if (value === undefined || value === null) {
      validated[key] = def.default
      continue
    }

    // Type coercion
    try {
      validated[key] = coerceType(value, def.type, def.default)
    } catch (e) {
      const error = e as Error
      warnings.push(`Variable "${key}": ${error.message}`)
      validated[key] = def.default
      continue
    }

    // Custom validation
    if (def.validate && !def.validate(validated[key] as string)) {
      if (strictMode) {
        throw new Error(`Variable "${key}" failed validation`)
      } else {
        warnings.push(`Variable "${key}" failed validation`)
      }
    }

    // Enum validation
    if (def.type === 'enum' && def.values && !def.values.includes(validated[key] as string)) {
      warnings.push(
        `Variable "${key}"="${validated[key]}" is not allowed. ` +
        `Allowed: ${def.values.join(', ')}`
      )
    }
  }

  // Log warnings
  if (warnings.length > 0) {
    console.warn(`[FrontendConfig] Warnings:\n  - ${warnings.join('\n  - ')}`)
  }

  // Add read-only environment
  validated.VITE_ENV = process.env.NODE_ENV || 'development'

  return validated
}

/**
 * Create Vite defines for build-time injection
 */
function createViteDefines(
  config: Record<string, CoercedValue>,
  _schema: Schema
): Record<string, string> {
  const defines: Record<string, string> = {}

  for (const [key, value] of Object.entries(config)) {
    // Only VITE_ prefixed variables should be defined
    if (!key.startsWith('VITE_')) {
      continue
    }

    // Create build-time constant
    const serialized = JSON.stringify(value)
    defines[`import.meta.env.${key}`] = serialized
  }

  return defines
}

/**
 * Type definition mapping
 */
interface TypeDefinitions {
  [key: string]: string
}

/**
 * Generate TypeScript definitions
 */
function generateTypeDefinitions(
  _config: Record<string, CoercedValue>,
  schema: Schema,
  verbose: boolean = false
): void {
  const typeDefinitions: TypeDefinitions = {}

  for (const [key, def] of Object.entries(schema)) {
    if (!key.startsWith('VITE_')) continue

    // Generate type based on schema
    let tsType = 'string'

    if (def.type === 'number') {
      tsType = 'number'
    } else if (def.type === 'boolean') {
      tsType = 'boolean'
    } else if (def.type === 'array') {
      tsType = 'string[]'
    } else if (def.type === 'object') {
      tsType = 'Record<string, unknown>'
    } else if (def.type === 'enum' && def.values) {
      tsType = def.values.map((v: unknown): string => {
        if (typeof v === 'string') return `'${v}'`
        return String(v)
      }).join(' | ')
    }

    typeDefinitions[key] = tsType
  }

  // Generate ImportMetaEnv interface
  const interfaceDef = `
// Auto-generated by env-config-plugin
// DO NOT EDIT - This file is generated during build

interface ImportMetaEnv {
  ${Object.entries(typeDefinitions).map(([key, type]) =>
    `readonly ${key}: ${type}`
  ).join('\n  ')}
  ${Object.entries(typeDefinitions).length > 0 ? '' : '// No VITE_ variables defined'}
}
`

  // Write to src/env.d.ts
  const outputPath = path.resolve(process.cwd(), 'src/env.d.ts')
  try {
    // Ensure src directory exists
    const srcDir = path.resolve(process.cwd(), 'src')
    if (!fs.existsSync(srcDir)) {
      fs.mkdirSync(srcDir, { recursive: true })
    }

    fs.writeFileSync(outputPath, interfaceDef.trim() + '\n')
    if (verbose) {
      console.log(`[FrontendConfig] Generated TypeScript definitions: ${outputPath}`)
    }
  } catch (e) {
    const error = e as Error
    console.warn(`[FrontendConfig] Failed to write TypeScript definitions:`, error.message)
  }
}

/**
 * Create Vite environment configuration plugin
 *
 * @param schema - Frontend configuration schema
 * @param options - Plugin options
 * @returns Vite plugin object
 */
function envConfigPlugin(
  schema: Schema,
  options: EnvConfigPluginOptions = {}
): Plugin {
  const {
    strictMode = false,
    verbose = false,
    mode = null  // Will be detected from Vite's mode
  } = options

  return {
    name: 'env-config',

    // Runs during config phase (before build)
    config(_config, { command, mode: viteMode }: ViteConfigContext) {
      // Detect environment from Vite's mode
      const detectedEnv = mode || viteMode || 'development'

      console.log(`[FrontendConfig] Mode: ${detectedEnv}`)
      console.log(`[FrontendConfig] Command: ${command}`)

      // 1. Load .env files
      const envSources: EnvSource[] = [
        { name: '.env', data: loadDotenv('.env', verbose) },
        { name: `.env.${detectedEnv}`, data: loadDotenv(`.env.${detectedEnv}`, verbose) },
        { name: `.env.${detectedEnv}.local`, data: loadDotenv(`.env.${detectedEnv}.local`, verbose) },
      ]

      // 2. Get system ENV (only VITE_ prefixed)
      const systemEnv = getViteEnvVars()

      // 3. Merge with priority (System ENV > .env files)
      const mergedEnv = mergeSources([
        { name: 'dotenv files', data: mergeDotenv(envSources) },
        { name: 'System ENV', data: systemEnv }
      ])

      // 4. Validate against schema
      const validated = validateConfig(mergedEnv, schema, strictMode)

      // 5. Create Vite defines for build-time injection
      const defines = createViteDefines(validated, schema)

      // 6. Generate TypeScript definitions
      generateTypeDefinitions(validated, schema, verbose)

      // 7. Return Vite config
      return {
        define: {
          __VUE_PROD_DEVTOOLS__: false,
          __VUE_OPTIONS_API__: false,
          ...defines
        },
        base: (validated.VITE_BASE_PATH as string) || '/',
        // Additional config based on environment
        ...(command === 'build' && {
          build: {
            sourcemap: detectedEnv === 'development',
            minify: detectedEnv === 'production' ? 'esbuild' : false
          }
        })
      }
    }
  }
}

export { envConfigPlugin }
export default { envConfigPlugin }
