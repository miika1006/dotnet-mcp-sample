# openapi — MCP server generated from an OpenAPI document

A .NET 10 MCP server that reads an OpenAPI document at startup and exposes
each operation as an MCP tool. The demo source is `SampleWmsApi`, a tiny
SQLite-backed Minimal API that ships alongside the MCP server.

## Layout

```
openapi/
├── SampleWmsApi/           # demo source-of-truth REST API (SQLite)
└── McpServer.OpenApi/      # the MCP server that consumes the OpenAPI doc
```

## How it works

1. `SampleWmsApi` uses the built-in `Microsoft.AspNetCore.OpenApi` package
   (`AddOpenApi()` + `MapOpenApi()`) to expose an OpenAPI 3.1 document at
   `http://localhost:5080/openapi/v1.json`.
2. On startup, `McpServer.OpenApi` downloads that document, parses it with
   `Microsoft.OpenApi.Readers`, and for each `(path, operation)` generates an
   MCP tool whose:
   - `name` is the OpenAPI `operationId`.
   - `description` is the `summary` (or `description`).
   - `inputSchema` is a JSON Schema built from the operation's path/query
     parameters.
3. Tool calls are dispatched by `HttpToolInvoker`: it substitutes path
   parameters, appends query parameters, sends the request to the upstream
   API, and returns the response body as text content.

## Tools generated against `SampleWmsApi`

| Tool                  | Upstream endpoint                   |
| --------------------- | ----------------------------------- |
| `getWarehouses`       | `GET /warehouses`                   |
| `searchItems`         | `GET /items?q=…`                    |
| `getInventory`        | `GET /inventory/{warehouseId}`      |
| `listShipments`       | `GET /shipments?status=…`           |
| `getShipmentDetails`  | `GET /shipments/{id}`               |

## Prerequisites

- .NET 10 SDK
- Entra ID tenant

## 1. Run the demo API

```bash
cd openapi/SampleWmsApi
dotnet run
```

It creates/seeds `wms.db` on first run and listens on `http://localhost:5080`.
OpenAPI doc served at `http://localhost:5080/openapi/v1.json`.

## 2. Register & configure the MCP server in Entra ID

Same as the database sample — create an `mcp-wms-openapi` app registration,
expose an `mcp.access` scope, and drop the IDs into env vars:

```bash
export AzureAd__TenantId=<your-tenant-id>
export AzureAd__ClientId=<mcp-wms-openapi-client-id>
```

The `OpenApi:DocumentUrl` defaults to `http://localhost:5080/openapi/v1.json`
and `OpenApi:BaseUrl` defaults to `http://localhost:5080` — override via env
vars (`OpenApi__DocumentUrl`, `OpenApi__BaseUrl`) if needed.

## 3. Run the MCP server

```bash
cd openapi/McpServer.OpenApi
dotnet run
```

Listens on `http://localhost:5060/mcp`. On startup it logs how many tools
were generated; if the OpenAPI URL can't be reached, startup fails fast with
a clear error.

## 4. Connect from an AI client

Same shape as the database sample's `mcp.json`:

```json
{
  "mcpServers": {
    "wms-openapi": {
      "url": "http://localhost:5060/mcp",
      "auth": {
        "type": "oauth2",
        "authorizationUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/authorize",
        "tokenUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token",
        "scopes": ["api://<mcp-wms-openapi-client-id>/mcp.access"]
      }
    }
  }
}
```

## Limitations (kept intentionally simple)

- Only `GET` operations are wired up. Operations with request bodies are
  logged and skipped.
- Input schemas reflect parameter types only (string/integer/number/boolean).
  Complex object parameters fall back to `string`.
- Responses are returned verbatim as a single text content block.
