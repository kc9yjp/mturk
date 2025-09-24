using HumanInLoopMcpServer;
using HumanInLoopMcpServer.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Text.Json;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);

// Check if the server should run in WebSocket mode

// Configure services
builder.Services.AddSingleton<HumanResponseService>();
builder.Services.AddSingleton<McpServer>();
builder.Services.AddLogging();
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});


var app = builder.Build();

// Configure pipeline
app.UseCors();
app.UseWebSockets();

// Middleware to validate API keys for MCP paths only
app.Use(async (context, next) =>
{
    const string ApiKeyHeaderName = "X-API-KEY";
    var validApiKey = Environment.GetEnvironmentVariable("VALID_API_KEY");

    if (string.IsNullOrEmpty(validApiKey))
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsync("Server Error: API Key is not configured.");
        return;
    }

    if (context.Request.Path.StartsWithSegments("/mcp"))
    {
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var extractedApiKey) || extractedApiKey != validApiKey)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsync("Unauthorized: Invalid API Key");
            return;
        }
    }

    await next();
});

// Start the MCP server
var mcpServer = app.Services.GetRequiredService<McpServer>();
var humanService = app.Services.GetRequiredService<HumanResponseService>();

// Configure MCP endpoints
app.MapPost("/mcp", (Delegate)mcpServer.HandleMcpRequest);
app.MapGet("/mcp", (Delegate)mcpServer.HandleMcpStream);

// Configure WebSocket endpoint for human interface
app.MapGet("/human", (Delegate)humanService.HandleWebSocket);

// Serve a simple HTML interface for humans
app.MapGet("/", () => Results.Content(HtmlInterface.GetHtml(), "text/html"));

Console.WriteLine("Human-in-the-Loop MCP Server starting...");
Console.WriteLine("MCP endpoint: http://localhost:5000/mcp");
Console.WriteLine("Human interface: http://localhost:5000/");
Console.WriteLine("WebSocket endpoint: ws://localhost:5000/human");

app.Run("http://localhost:5000");
