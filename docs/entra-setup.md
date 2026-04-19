# Setting up Microsoft Entra ID for the MCP samples

Both MCP servers in this repo are protected by OAuth 2.1, with tokens issued
by Microsoft Entra ID and validated by `Microsoft.Identity.Web`. This guide
walks through the complete setup end-to-end, from app registration to
getting a working access token.

The instructions are the same for the `database/` and `openapi/` samples —
repeat them once per server if you want to run both (or reuse one API
registration for both; just set the connection string / OpenAPI URL per
server).

## Terminology

- **API app registration** — represents the MCP server itself. It **exposes**
  a scope (`mcp.access`) that other apps can request.
- **Client app registration** — represents the AI client (Claude Desktop,
  ChatGPT desktop connector, a test script, etc.). It **consumes** the
  scope above.
- **Tenant** — your Entra directory. Every object lives in a tenant.

## Prerequisites

- An Entra ID tenant (a personal Microsoft 365 Developer tenant works
  fine — sign up free at https://developer.microsoft.com/microsoft-365/dev-program).
- Permission in that tenant to create **App registrations** and grant
  **admin consent** (Application Administrator or Global Administrator).
- The Azure portal open at https://portal.azure.com → **Microsoft Entra ID**
  → **App registrations** (or https://entra.microsoft.com).

---

## Step 1 — Register the MCP server as an API

1. **App registrations → New registration**.
2. **Name**: `mcp-wms-api` (use `mcp-wms-db-api` and `mcp-wms-openapi-api`
   if you're registering a separate API per sample).
3. **Supported account types**: _Accounts in this organizational directory
   only (Single tenant)_. Single-tenant is simpler; multi-tenant works too
   but isn't needed for local samples.
4. **Redirect URI**: leave blank — the MCP server itself doesn't receive
   redirects; only the client app does.
5. Click **Register**.

On the **Overview** page copy:

- **Application (client) ID** → this becomes `AzureAd:ClientId` on the server.
- **Directory (tenant) ID** → this becomes `AzureAd:TenantId` on the server.

## Step 2 — Expose the `mcp.access` scope

Still in the **API** app registration:

1. Go to **Expose an API** → **Add** next to **Application ID URI**.
2. Accept the default URI (`api://<client-id>`) → **Save**.
3. **Add a scope**:
   - **Scope name**: `mcp.access`
   - **Who can consent?**: **Admins and users**
   - **Admin consent display name**: `Access the WMS MCP server`
   - **Admin consent description**: `Allows the client to call the WMS MCP server on behalf of the signed-in user.`
   - **User consent display name**: `Access WMS data`
   - **User consent description**: `Allow the app to read WMS data on your behalf.`
   - **State**: **Enabled**
   - Click **Add scope**.
4. The full scope identifier is now `api://<api-client-id>/mcp.access`.
   Make a note of it — the AI client needs it verbatim.

> **Why `access_as_user` isn't used here**: the MCP spec treats the server
> as a protected resource with user-delegated access; `mcp.access` is a
> clearer name for this purpose, but `Microsoft.Identity.Web` accepts any
> scope name you pick — just keep the server's `AzureAd:Scopes` setting in
> sync with what you chose here.

## Step 3 — Register the AI client app

This is the app the AI client (or a test script) authenticates as when
calling the MCP server.

1. **App registrations → New registration**.
2. **Name**: `mcp-wms-client`.
3. **Supported account types**: same as the API (single-tenant).
4. **Redirect URI**: choose **Public client/native (mobile & desktop)** and
   enter `http://localhost`. Claude Desktop and similar tools use the
   loopback flow, so this works for all of them. If you'll only ever call
   the API from a script using device code flow, you can skip the redirect
   URI and enable **Allow public client flows** under
   **Authentication → Advanced settings**.
5. **Register**.
6. In the new registration, go to **Authentication** and ensure **Allow
   public client flows** is set to **Yes**. Save.

Copy the client app's **Application (client) ID** — the AI client needs it.

## Step 4 — Give the client app permission to call the API

Back in the **client** app registration:

1. **API permissions → Add a permission**.
2. **My APIs** → select `mcp-wms-api`.
3. **Delegated permissions** → tick `mcp.access` → **Add permissions**.
4. Click **Grant admin consent for <tenant>** (admin-only). Consent state
   should now read **Granted for <tenant>** in green.

## Step 5 — Configure the MCP server

Put the two IDs from **Step 1** into the server. Either edit
`appsettings.Development.json` or export environment variables — env vars
are safer so secrets/IDs don't land in git.

**For `database/McpServer.Database`:**

```bash
cd database/McpServer.Database
export AzureAd__TenantId=<tenant-id-from-step-1>
export AzureAd__ClientId=<api-app-client-id-from-step-1>
export AzureAd__Scopes=mcp.access
dotnet run
```

**For `openapi/McpServer.OpenApi`:**

```bash
cd openapi/McpServer.OpenApi
export AzureAd__TenantId=<tenant-id-from-step-1>
export AzureAd__ClientId=<api-app-client-id-from-step-1>
export AzureAd__Scopes=mcp.access
dotnet run
```

The server now validates incoming `Authorization: Bearer <token>` headers
against your tenant. Every request without a valid token for the
`mcp.access` scope returns `401 Unauthorized`.

## Step 6 — Smoke-test with a real token

Use the Azure CLI to acquire a user token, then call the MCP server.

```bash
# One-time: sign in with the CLI
az login --tenant <tenant-id>

# Acquire a token for the API (requires the client-app consent from Step 4)
TOKEN=$(az account get-access-token \
    --resource api://<api-app-client-id> \
    --query accessToken -o tsv)

# MCP tools/list
curl -s http://localhost:5050/mcp \
    -H "Authorization: Bearer $TOKEN" \
    -H "Content-Type: application/json" \
    -H "Accept: application/json, text/event-stream" \
    -d '{"jsonrpc":"2.0","id":1,"method":"tools/list"}'
```

Expected: a JSON-RPC response listing the MCP tools. A `401` means the
token is missing, expired, for the wrong resource, or doesn't have the
`mcp.access` scope.

### Alternative: device code flow without Azure CLI

If you can't install `az`, `Microsoft.Identity.Client` can do the same
with a device code prompt. Any MSAL-enabled utility works; the key
parameters are:

- Authority: `https://login.microsoftonline.com/<tenant-id>`
- Client ID: the **client** app's client ID (Step 3)
- Scope: `api://<api-app-client-id>/mcp.access`

## Step 7 — Connect an AI client (Claude Desktop)

Drop this into `claude_desktop_config.json` (or the equivalent `mcp.json`),
substituting the IDs you captured:

```json
{
  "mcpServers": {
    "wms-database": {
      "url": "http://localhost:5050/mcp",
      "auth": {
        "type": "oauth2",
        "authorizationUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/authorize",
        "tokenUrl": "https://login.microsoftonline.com/<tenant-id>/oauth2/v2.0/token",
        "clientId": "<mcp-wms-client-client-id>",
        "scopes": ["api://<api-app-client-id>/mcp.access"]
      }
    }
  }
}
```

The first time Claude Desktop calls the server it opens a browser, asks
you to sign in, and caches the resulting access + refresh tokens.

Clients that implement RFC 9728 (OAuth protected-resource metadata) can
discover most of these values from
`http://localhost:5050/.well-known/oauth-protected-resource` — the MCP
server exposes it, so for those clients just the `url` plus a `clientId`
is usually enough.

---

## Configuration reference

| Setting                | Where                                    | Meaning                                                    |
| ---------------------- | ---------------------------------------- | ---------------------------------------------------------- |
| `AzureAd:Instance`     | `appsettings.json`                       | `https://login.microsoftonline.com/` (default is fine)     |
| `AzureAd:TenantId`     | env `AzureAd__TenantId`                  | Directory (tenant) ID from Step 1                          |
| `AzureAd:ClientId`     | env `AzureAd__ClientId`                  | **API** app's client ID (not the AI client's)              |
| `AzureAd:Scopes`       | env `AzureAd__Scopes`                    | Scope name from Step 2 (default `mcp.access`)              |

Environment variables win over `appsettings.json`, and the double
underscore `__` is the ASP.NET Core convention for nested keys.

## Troubleshooting

**`401 Unauthorized` on every request.**
Check the server log — `Microsoft.Identity.Web` explains exactly why a
token was rejected (`IDX10205: Issuer validation failed`,
`IDX10511: Signature validation failed`, etc.). Most common causes:

- Token was obtained for the wrong resource. The `aud` claim in the token
  must equal `api://<api-app-client-id>`. Decode the token at
  https://jwt.ms to check.
- Token was obtained from the wrong tenant. The `iss` claim must be
  `https://login.microsoftonline.com/<tenant-id>/v2.0` (or the v1
  equivalent if you requested a v1 token).
- `mcp.access` scope wasn't granted. The `scp` claim must contain
  `mcp.access`.

**`AADSTS65001: The user or administrator has not consented to use the application`.**
Go back to Step 4 and click **Grant admin consent**.

**Token works once, then fails.**
You probably got a v1.0 token (issuer `.../<tenant-id>/`, no `/v2.0`).
Request a v2 token by explicitly passing `scope=api://<id>/mcp.access`
instead of `resource=api://<id>` — or configure the server for v1
tokens by setting `AzureAd:TokenValidationParameters:ValidIssuers` to
include both URLs. `Microsoft.Identity.Web` accepts v2 tokens out of the
box with the config shown above.

**Claude Desktop loops on sign-in.**
Your client app probably isn't set up for public-client flows. In
**Authentication → Advanced settings**, ensure **Allow public client flows**
is **Yes** and a loopback redirect URI (`http://localhost`) is present.

## Cleaning up

Delete the two app registrations from **App registrations → Owned
applications** when you're done. The SQLite/Postgres data volumes are
local; removing them is covered in each sample's README.
