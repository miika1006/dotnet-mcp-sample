using System.Text.Json;
using McpServer.OpenApi.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;
using ModelContextProtocol.Protocol;

var builder = WebApplication.CreateBuilder(args);

var documentUrl = new Uri(builder.Configuration["OpenApi:DocumentUrl"]
    ?? throw new InvalidOperationException("Missing OpenApi:DocumentUrl"));
var upstreamBaseUrl = new Uri(builder.Configuration["OpenApi:BaseUrl"]
    ?? new Uri(documentUrl, "/").ToString());

// Load tools once at startup using a throwaway HttpClient — avoids BuildServiceProvider anti-pattern.
// If the upstream OpenAPI doc is down, we fail fast with a clear error.
Dictionary<string, OpenApiToolDescriptor> toolsByName;
using (var loaderHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
using (var startupLoggerFactory = LoggerFactory.Create(b => b.AddConsole()))
{
    var loader = new OpenApiToolLoader(loaderHttp, startupLoggerFactory.CreateLogger<OpenApiToolLoader>());
    var tools = await loader.LoadAsync(documentUrl, CancellationToken.None);
    toolsByName = tools.ToDictionary(t => t.Name, StringComparer.Ordinal);
}
builder.Services.AddSingleton<IReadOnlyDictionary<string, OpenApiToolDescriptor>>(toolsByName);

builder.Services.AddHttpClient<HttpToolInvoker>(c =>
{
    c.BaseAddress = upstreamBaseUrl;
    c.Timeout = TimeSpan.FromSeconds(30);
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
builder.Services.AddAuthorization();

builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithListToolsHandler((ctx, ct) =>
    {
        var toolList = toolsByName.Values
            .Select(d => new Tool
            {
                Name = d.Name,
                Description = d.Description,
                InputSchema = JsonSerializer.SerializeToElement(d.InputSchema),
            })
            .ToList();
        return ValueTask.FromResult(new ListToolsResult { Tools = toolList });
    })
    .WithCallToolHandler(async (ctx, ct) =>
    {
        var name = ctx.Params?.Name
            ?? throw new InvalidOperationException("Missing tool name.");
        if (!toolsByName.TryGetValue(name, out var descriptor))
        {
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = $"Unknown tool: {name}" }]
            };
        }

        var args = ctx.Params?.Arguments ?? new Dictionary<string, JsonElement>();
        var invoker = ctx.Services!.GetRequiredService<HttpToolInvoker>();
        try
        {
            var body = await invoker.InvokeAsync(descriptor, args, ct);
            return new CallToolResult
            {
                Content = [new TextContentBlock { Text = body }]
            };
        }
        catch (Exception ex)
        {
            return new CallToolResult
            {
                IsError = true,
                Content = [new TextContentBlock { Text = ex.Message }]
            };
        }
    });

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();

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
