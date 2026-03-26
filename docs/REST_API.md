# REST API Documentation

Complete guide to the REST API component of the DAWPerformOnCodes application.

## Overview

The REST API provides CRUD operations for product management and hosts the MCP server for AI tool integration.

**Location:** `c_sharp/rest_api/`
**Port:** 15000
**Framework:** ASP.NET Core 8.0 (Minimal APIs)

## Quick Reference

| Endpoint | Method | Description |
|----------|--------|-------------|
| `/products` | GET | Get all products |
| `/products/{id}` | GET | Get product by ID |
| `/products` | POST | Create new product |
| `/products/{id}` | PUT | Update product |
| `/products/{id}` | DELETE | Delete product |
| `/health` | GET | Health check |
| `/mcp` | POST | MCP server |
| `/swagger` | GET | API documentation |

## Endpoints

### GET /products

Get all products from the database.

**Request:**
```http
GET /products HTTP/1.1
Host: localhost:15000
```

**Response:** 200 OK
```json
[
  {
    "id": "550e8400-e29b-41d4-a716-446655440001",
    "name": "Sample Product",
    "description": "A sample product description",
    "price": 99.99,
    "stock": 10
  }
]
```

---

### GET /products/{id}

Get a specific product by GUID ID.

**Request:**
```http
GET /products/550e8400-e29b-41d4-a716-446655440001 HTTP/1.1
Host: localhost:15000
```

**Response:** 200 OK
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Sample Product",
  "description": "A sample product description",
  "price": 99.99,
  "stock": 10
}
```

**Response:** 404 Not Found
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404
}
```

---

### POST /products

Create a new product.

**Request:**
```http
POST /products HTTP/1.1
Host: localhost:15000
Content-Type: application/json

{
  "name": "New Product",
  "description": "A new product description",
  "price": 149.99,
  "stock": 25
}
```

**Response:** 201 Created
```json
{
  "id": "new-guid-here",
  "name": "New Product",
  "description": "A new product description",
  "price": 149.99,
  "stock": 25
}
```

**Location Header:** `/products/new-guid-here`

**Validation Errors:** 400 Bad Request
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Price": ["Price must be greater than 0"],
    "Name": ["Name is required"]
  }
}
```

---

### PUT /products/{id}

Update an existing product.

**Request:**
```http
PUT /products/550e8400-e29b-41d4-a716-446655440001 HTTP/1.1
Host: localhost:15000
Content-Type: application/json

{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Updated Product",
  "description": "Updated description",
  "price": 199.99,
  "stock": 15
}
```

**Response:** 200 OK
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440001",
  "name": "Updated Product",
  "description": "Updated description",
  "price": 199.99,
  "stock": 15
}
```

**Response:** 404 Not Found
(Product with specified ID does not exist)

---

### DELETE /products/{id}

Delete a product by ID.

**Request:**
```http
DELETE /products/550e8400-e29b-41d4-a716-446655440001 HTTP/1.1
Host: localhost:15000
```

**Response:** 204 No Content
(Product successfully deleted)

**Response:** 404 Not Found
(Product with specified ID does not exist)

---

### GET /health

Health check endpoint for monitoring.

**Request:**
```http
GET /health HTTP/1.1
Host: localhost:15000
```

**Response:** 200 OK
```json
{
  "status": "healthy",
  "database": "connected",
  "timestamp": "2026-03-26T07:30:00Z"
}
```

---

### POST /mcp

MCP server endpoint for AI tool integration.

**Documentation:** See [MCP_SERVER.md](./MCP_SERVER.md)

---

## Data Models

### Product

```csharp
public record Product(
    Guid Id,
    [Required] string Name,
    [Required] string Description,
    [Range(0.01, double.MaxValue)] decimal Price,
    [Range(0, int.MaxValue)] int Stock
);
```

**Fields:**
- `Id` (GUID) - Unique identifier
- `Name` (string, required) - Product name
- `Description` (string, required) - Product description
- `Price` (decimal, > 0) - Product price
- `Stock` (int, >= 0) - Stock quantity
- `category_id` (string, optional) - Category identifier (used in MCP tools)

**Note:** The `category_id` field is returned by MCP tools that support category filtering (search_products, get_products_by_category) but may not be present in all REST API responses.

## Database

### SQLite

**Location:** `c_sharp/rest_api/Database/data/restapi.db`

### Schema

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

### Auto-Setup

The database automatically initializes on startup:

1. Runs migrations from `Database/Migrations/*.sql`
2. Runs seeders from `Database/Seeders/*.sql`
3. Tracks migrations in `_migrations` table

## Configuration

### appsettings.json

```json
{
  "Database": {
    "ConnectionString": "Data Source=./Database/data/restapi.db"
  },
  "Kestrel": {
    "Endpoints": {
      "Http": {
        "Url": "http://localhost:15000"
      }
    }
  }
}
```

### Environment Variables

```bash
# Database
Database__ConnectionString=Data Source=/data/restapi.db

# Server
ASPNETCORE_URLS=http://+:15000
```

## Swagger/OpenAPI

Access Swagger UI at: `http://localhost:15000/swagger`

**Features:**
- Interactive API documentation
- Try-it-out functionality
- Request/response schemas
- Example values

---

*For deployment, see: [DEPLOYMENT.md](./DEPLOYMENT.md)*
*For MCP integration, see: [MCP_SERVER.md](./MCP_SERVER.md)*
