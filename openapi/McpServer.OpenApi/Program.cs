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

Dictionary<string, OpenApiTool> toolsByName;
using (var loaderHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) })
using (var lf = LoggerFactory.Create(b => b.AddConsole()))
{
    var bridge = new OpenApiBridge(loaderHttp, lf.CreateLogger<OpenApiBridge>());
    toolsByName = (await bridge.LoadAsync(documentUrl, CancellationToken.None))
        .ToDictionary(t => t.Name, StringComparer.Ordinal);
}
builder.Services.AddSingleton<IReadOnlyDictionary<string, OpenApiTool>>(toolsByName);

builder.Services.AddHttpClient<OpenApiBridge>(c =>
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
    .WithListToolsHandler((ctx, ct) => ValueTask.FromResult(new ListToolsResult
    {
        Tools = toolsByName.Values.Select(t => new Tool
        {
            Name = t.Name,
            Description = t.Description,
            InputSchema = JsonSerializer.SerializeToElement(t.InputSchema),
        }).ToList()
    }))
    .WithCallToolHandler(async (ctx, ct) =>
    {
        var name = ctx.Params?.Name ?? throw new InvalidOperationException("Missing tool name.");
        if (!toolsByName.TryGetValue(name, out var tool))
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = $"Unknown tool: {name}" }] };
        try
        {
            var body = await ctx.Services!.GetRequiredService<OpenApiBridge>()
                .InvokeAsync(tool, ctx.Params?.Arguments ?? new Dictionary<string, JsonElement>(), ct);
            return new CallToolResult { Content = [new TextContentBlock { Text = body }] };
        }
        catch (Exception ex)
        {
            return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = ex.Message }] };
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
