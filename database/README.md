# database — MCP server over PostgreSQL (WMS sample)

A minimal .NET 10 MCP server that exposes a small Warehouse Management System
dataset from PostgreSQL as MCP tools, gated by Microsoft Entra ID (OAuth 2.1)
and using the Streamable HTTP transport.

## Layout

```
database/
├── docker-compose.yml        # Postgres 18, auto-seeds from db/init.sql
├── db/init.sql               # WMS schema + seed data
└── McpServer.Database/       # the MCP server
```

## Tools exposed

| Tool                 | Description                                                   |
| -------------------- | ------------------------------------------------------------- |
| `ListWarehouses`     | List all warehouses.                                          |
| `SearchItems`        | Search items by SKU or name (case-insensitive partial match). |
| `GetInventory`       | Get current inventory for a warehouse.                        |
| `ListShipments`      | List recent shipments, optionally filtered by status.         |
| `GetShipmentDetails` | Get a shipment header plus its line items.                    |

## Prerequisites

- .NET 10 SDK
- Docker
- Entra ID tenant (only needed to actually call the server end-to-end)

## 1. Start PostgreSQL

```bash
cd database
docker compose up -d
```

`init.sql` runs automatically on first startup, creating the WMS schema and
seed data. Note: the image is `postgres:18`; its `PGDATA` path differs from
older majors, so this compose uses a named volume (`wms-pgdata-18`) — if you
previously ran an older Postgres here, don't reuse its data dir.

## 2. Register the API in Entra ID

1. **App registration → New registration**. Give it a name, e.g. `mcp-wms-api`.
2. **Expose an API → Add a scope**:
   - Scope name: `mcp.access`
   - Who can consent: Admins and users
   - Accept defaults for the rest.
3. Copy **Application (client) ID** and **Directory (tenant) ID**.
4. Create a second app registration for the AI client, or use an existing one,
   and add delegated permission to the `mcp.access` scope above.

## 3. Configure the server

Either edit `McpServer.Database/appsettings.Development.json` or set env vars:

```bash
export AzureAd__TenantId=<your-tenant-id>
export AzureAd__ClientId=<mcp-wms-api-client-id>
```

The connection string defaults to `Host=localhost;Port=5432;Username=wms;Password=wms;Database=wms`.

## 4. Run

```bash
cd McpServer.Database
dotnet run
```

Server listens on `http://localhost:5050/mcp`.

- `GET /.well-known/oauth-protected-resource` — MCP authorization metadata.
- `POST /mcp` — MCP JSON-RPC endpoint (requires `Authorization: Bearer <access-token>`).

Without a token: `401 Unauthorized`. With a valid token for the `mcp.access`
scope: MCP `tools/list` returns the five tools above.

## 5. Connect from an AI client

Claude Desktop `mcp.json` entry:

```json
{
  "mcpServers": {
    "wms-database": {
      "url": "http://localhost:5050/mcp",
      "auth": {
        "type": "oauth2",
        "authorizationUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/authorize",
        "tokenUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token",
        "scopes": ["api://<mcp-wms-api-client-id>/mcp.access"]
      }
    }
  }
}
```

(For clients that auto-discover via `/.well-known/oauth-protected-resource`, just
the URL is sufficient.)
