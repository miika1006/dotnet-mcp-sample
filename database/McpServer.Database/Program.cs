using McpServer.Database.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Wms")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Wms");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddSingleton<WmsRepository>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
builder.Services.AddAuthorization();

builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithToolsFromAssembly();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

// MCP spec: clients discover the authorization server via this metadata endpoint.
app.MapGet("/.well-known/oauth-protected-resource", (IConfiguration config) =>
{
    var tenantId = config["AzureAd:TenantId"];
    var clientId = config["AzureAd:ClientId"];
    var scope = config["AzureAd:Scopes"] ?? "mcp.access";
    return Results.Json(new
    {
        resource = $"api://{clientId}",
        authorization_servers = new[] { $"https://login.microsoftonline.com/{tenantId}/v2.0" },
        scopes_supported = new[] { scope },
        bearer_methods_supported = new[] { "header" }
    });
});

app.MapMcp("/mcp").RequireAuthorization();

app.Run();
