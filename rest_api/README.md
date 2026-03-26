# DAWPerformOnCodes REST API

Minimal API with SQLite database, MCP Server, and auto-setup migrations.

## Overview

REST API providing CRUD operations for Products with SQLite database persistence and MCP (Model Context Protocol) server for AI/LLM tool integration.

## Features

| Feature | Description |
|---------|-------------|
| Minimal APIs | Reduced boilerplate with ASP.NET Core 8.0 |
| SQLite | Embedded database with WAL mode |
| Auto-setup | Runs migrations and seeders on startup |
| Swagger | OpenAPI documentation at `/swagger` |
| MCP Server | Exposes tools at `/mcp` endpoint |
| CORS | Cross-origin support |
| Problem Details | Structured error handling |
| Validation | Data annotations on models |

## Architecture

```mermaid
graph LR
    Client["Client"] -->|"HTTP REST"| Endpoints["/products Endpoints"]
    Client -->|"HTTP MCP<br/>SSE Transport"| MCP["/mcp MCP Server"]
    Endpoints --> Database["SQLite Database"]
    MCP --> ProductTools["ProductTools<br/>MCP Tool Functions"]
    ProductTools --> Database

    classDef client fill:#e1f5fe,stroke:#01579b,stroke-width:2px
    classDef api fill:#e8f5e9,stroke:#1b5e20,stroke-width:2px
    classDef mcp fill:#f3e5f5,stroke:#4a148c,stroke-width:2px
    classDef db fill:#fff3e0,stroke:#e65100,stroke-width:2px

    class Client client
    class Endpoints api
    class MCP,ProductTools mcp
    class Database db
```

## Project Structure

```
rest_api/
├── Program.cs              # Entry point with API + MCP + EnvConfig
├── rest_api.csproj         # Project configuration
├── .env                    # Environment configuration (base)
├── .env.development        # Development environment overrides
├── .env.production         # Production environment overrides
├── .env.example            # Configuration template
├── Configuration/
│   └── RestApiConfigSchema.cs  # EnvConfig schema definitions
├── Database/               # Database layer
│   ├── DatabaseSetup.cs    # Auto-setup service
│   ├── Migrations/         # Migration SQL scripts
│   │   └── 001_create_products_table.sql
│   ├── Seeders/            # Seeder SQL scripts
│   │   └── 001_seed_products.sql
│   └── data/
│       └── restapi.db      # SQLite database (persistent)
├── MCP/                    # MCP Server tools
│   └── ProductTools.cs     # MCP tool functions
├── Dockerfile              # Docker build
└── fly.toml                # Fly.io configuration
```

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| GET | `/products` | Get all products |
| GET | `/products/{id}` | Get product by ID |
| POST | `/products` | Create new product |
| PUT | `/products/{id}` | Update product |
| DELETE | `/products/{id}` | Delete product |
| GET | `/health` | Health check |
| GET | `/swagger` | API documentation |

### Product Model

```csharp
public record Product(
    Guid Id,           // Unique identifier
    string Name,       // Product name (required)
    string Description, // Product description
    decimal Price,     // Price (required, > 0)
    int Stock          // Stock quantity (>= 0)
);
```

## MCP Server

The `/mcp` endpoint exposes MCP tools for AI/LLM integration.

### Available Tools

| Tool | Description | Parameters |
|------|-------------|------------|
| `list_products` | List all products | None |
| `get_product` | Get product by ID | `id` (string) |
| `create_product` | Create new product | `name`, `description`, `price`, `stock` |
| `update_product` | Update existing product | `id`, `name`, `description`, `price`, `stock` |
| `delete_product` | Delete product | `id` (string) |

### MCP Tool Example

```json
{
  "name": "create_product",
  "description": "Create a new product with the provided details",
  "inputSchema": {
    "type": "object",
    "properties": {
      "name": { "type": "string" },
      "description": { "type": "string" },
      "price": { "type": "number" },
      "stock": { "type": "integer" }
    },
    "required": ["name", "price", "stock"]
  }
}
```

## Example Requests

### Get All Products
```bash
curl http://localhost:15000/products
```

### Create Product
```bash
curl -X POST http://localhost:15000/products \
  -H "Content-Type: application/json" \
  -d '{
    "name": "New Product",
    "description": "A new product",
    "price": 99.99,
    "stock": 10
  }'
```

### Update Product
```bash
curl -X PUT http://localhost:15000/products/550e8400-new-product \
  -H "Content-Type: application/json" \
  -d '{
    "id": "550e8400-new-product",
    "name": "Updated Product",
    "description": "Updated description",
    "price": 149.99,
    "stock": 20
  }'
```

### Delete Product
```bash
curl -X DELETE http://localhost:15000/products/550e8400-new-product
```

### Health Check
```bash
curl http://localhost:15000/health
```

Response:
```json
{
  "status": "healthy",
  "database": "connected",
  "timestamp": "2026-03-26T07:30:00Z"
}
```

## Database Setup

### Auto-Setup Flow

On startup, the application automatically:

1. Creates `Database/data/` directory
2. Opens SQLite database connection
3. Enables WAL mode for better performance
4. Runs migrations from `Database/Migrations/`
5. Runs seeders from `Database/Seeders/`
6. Tracks migrations in `_migrations` table

### Migration Example

**File**: `Database/Migrations/001_create_products_table.sql`
```sql
CREATE TABLE IF NOT EXISTS products (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    description TEXT,
    price REAL NOT NULL,
    stock INTEGER NOT NULL DEFAULT 0,
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);
```

### Seeder Example

**File**: `Database/Seeders/001_seed_products.sql`
```sql
INSERT OR IGNORE INTO products (id, name, description, price, stock) VALUES
    ('550e8400-e29b-41d4-a716-446655440001', 'Laptop', 'High-performance laptop', 1299.99, 50),
    ('550e8400-e29b-41d4-a716-446655440002', 'Mouse', 'Wireless mouse', 29.99, 200),
    ('550e8400-e29b-41d4-a716-446655440003', 'Keyboard', 'Mechanical keyboard', 89.99, 100);
```

## Configuration

### Environment Configuration (.env files)

**IMPORTANT:** This service uses **.env files** with **DotNetEnv + EnvConfig** for configuration management.

**Configuration Priority Chain (LOWEST → HIGHEST):**
```
1. Schema Defaults (code) → 2. .env → 3. .env.{Environment} → 4. System ENV
```

**Setup for Local Development:**
```bash
cd rest_api
cp .env.example .env.development
# Edit .env.development with your local settings
```

**Key Configuration Variables:**

| Variable | Description | Default |
|----------|-------------|---------|
| `Database__ConnectionString` | SQLite database path | `./Database/data/restapi.db` |
| `Kestrel__Endpoints__Http__Url` | Server bind URL | `http://localhost:15000` |
| `LOG_LEVEL` | Logging level | `Information` |
| `DEBUG_MODE` | Debug mode flag | `false` |

**.env.development Example:**
```bash
# Database Configuration
Database__ConnectionString=Data Source=./Database/data/restapi.db

# Server Configuration
Kestrel__Endpoints__Http__Url=http://localhost:15000

# Logging Configuration
LOG_LEVEL=Information
DEBUG_MODE=false
```

**Double underscore (`__`) maps to colon (`:`) in .NET configuration.**

### appsettings.json

**DEPRECATED:** Only used for `Logging` and `AllowedHosts` configuration.

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

**All application configuration should use .env files.**

## Development

### Installation
```bash
cd rest_api
dotnet restore
```

### Run Development Server
```bash
dotnet run
# API: http://localhost:15000
# Swagger: http://localhost:15000/swagger
# MCP: http://localhost:15000/mcp
```

### Build for Production
```bash
dotnet build -c Release
```

## Deployment

### Fly.io

**Configuration** (`fly.toml`):
```toml
app = "dawperformoncodes-csharp-api"
primary_region = "sin"

[env]
  ASPNETCORE_URLS = "http://+:15000"
  ASPNETCORE_ENVIRONMENT = "Production"
  Database__ConnectionString = "Data Source=/data/restapi.db"

[http_service]
  internal_port = 15000
  force_https = true

[[mounts]]
  source = "sqlite_data"
  destination = "/data"
```

**Deploy**:
```bash
fly deploy
```

### Docker

```bash
docker build -t dawperformoncodes-csharp-api .
docker run -p 15000:15000 dawperformoncodes-csharp-api
```

## Troubleshooting

### Issue: Port 15000 already in use
```bash
# Find and kill process
lsof -i :15000
kill -9 <PID>
```

### Issue: Database initialization failed
1. Check `Database/data/` directory exists
2. Verify `Microsoft.Data.Sqlite` package is installed
3. Check connection string in `appsettings.json`

### Issue: MCP tools not accessible
1. Verify `/mcp` endpoint is mapped in `Program.cs`
2. Check `app.MapMcp()` is called before other middleware
3. Ensure MCP SDK package is installed

## Management Scripts

From the parent `c_sharp/` directory:

```bash
# Start REST API
./bin/start-rest-api.sh

# Start with build
./bin/start-rest-api.sh --build

# Show logs in foreground
./bin/start-rest-api.sh --logs

# Check status
./bin/status.sh
```

## Technology Stack

| Component | Technology |
|-----------|-----------|
| Framework | ASP.NET Core 8.0 (Minimal APIs) |
| Database | SQLite (Microsoft.Data.Sqlite) |
| Documentation | Swagger/OpenAPI (Swashbuckle) |
| MCP | ModelContextProtocol.Server |
| Validation | Data Annotations |
| Error Handling | Problem Details |

## License

MIT
