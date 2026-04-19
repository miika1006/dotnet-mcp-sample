# .NET MCP Server Samples

A small collection of Model Context Protocol (MCP) server samples in .NET 10,
each using the official [C# SDK](https://github.com/modelcontextprotocol/csharp-sdk).
Every sample exposes the **Streamable HTTP** transport so it can be consumed
directly by AI clients such as Claude and ChatGPT, and is gated by OAuth 2.1
(Microsoft Entra ID) as required by the MCP authorization spec.

## Samples

| Folder                 | What it does                                                                 |
| ---------------------- | ---------------------------------------------------------------------------- |
| [`database/`](./database/) | MCP server over a small WMS dataset in PostgreSQL. Read-only tools for warehouses, items, inventory, and shipments. |
| [`openapi/`](./openapi/)   | MCP server that reads an OpenAPI document at startup and exposes each operation as an MCP tool. Ships with a tiny SQLite-backed WMS web API as the demo target. |

## Prerequisites

- .NET 10 SDK
- Docker (for the `database/` sample)
- A Microsoft Entra ID tenant — see [**docs/entra-setup.md**](./docs/entra-setup.md) for the full auth setup walkthrough.

## Shared tech

- `ModelContextProtocol.AspNetCore` **1.2.0**
- `Microsoft.Identity.Web` **4.7.0**
- Built-in ASP.NET Core OpenAPI (`Microsoft.AspNetCore.OpenApi` 10.x) where OpenAPI docs are generated.

See each sample's README for setup and run instructions.
