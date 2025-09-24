using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using HumanInLoopMcpServer.Services;
using HumanInLoopMcpServer.Models;

namespace HumanInLoopMcpServer;

public class McpServer
{
    private readonly ILogger<McpServer> _logger;
    private readonly HumanResponseService _humanService;
    private readonly JsonSerializerOptions _jsonOptions;

    public McpServer(ILogger<McpServer> logger, HumanResponseService humanService)
    {
        _logger = logger;
        _humanService = humanService;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task<IResult> HandleMcpRequest(HttpContext context)
    {
        try
        {
            var request = await JsonSerializer.DeserializeAsync<McpRequest>(context.Request.Body, _jsonOptions);

            if (request == null)
            {
                return Results.BadRequest(CreateError(-32700, "Parse error", null));
            }

            var response = await ProcessRequest(request);
            return Results.Json(response, _jsonOptions);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing MCP request");
            return Results.Json(CreateError(-32603, "Internal error", null), _jsonOptions);
        }
    }

    public async Task<IResult> HandleMcpStream(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return Results.BadRequest("WebSocket connection required");
        }

        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        // Handle streaming responses here if needed
        return Results.Empty;
    }

    private async Task<object> ProcessRequest(McpRequest request)
    {
        _logger.LogInformation($"Processing MCP request: {request.Method}");

        return request.Method switch
        {
            "initialize" => HandleInitialize(request),
            "tools/list" => HandleToolsList(request),
            "tools/call" => await HandleToolCall(request),
            "resources/list" => HandleResourcesList(request),
            "prompts/list" => HandlePromptsList(request),
            _ => CreateError(-32601, "Method not found", request.Id)
        };
    }

    private object HandleInitialize(McpRequest request)
    {
        return new McpResponse
        {
            Jsonrpc = "2.0",
            Id = request.Id,
            Result = new InitializeResult
            {
                ProtocolVersion = "2025-03-26",
                Capabilities = new ServerCapabilities
                {
                    Tools = new { },
                    Resources = new { },
                    Prompts = new { }
                },
                ServerInfo = new ServerInfo
                {
                    Name = "human-in-loop-mcp-server",
                    Version = "1.0.0"
                }
            }
        };
    }

    private object HandleToolsList(McpRequest request)
    {
        return new McpResponse
        {
            Jsonrpc = "2.0",
            Id = request.Id,
            Result = new ToolsListResult
            {
                Tools = new[]
                {
                    new Tool
                    {
                        Name = "ask_human",
                        Description = "Ask a human for input, advice, or decision making",
                        InputSchema = new
                        {
                            type = "object",
                            properties = new
                            {
                                question = new
                                {
                                    type = "string",
                                    description = "The question or prompt to present to the human"
                                },
                                context = new
                                {
                                    type = "string",
                                    description = "Additional context or background information"
                                },
                                options = new
                                {
                                    type = "array",
                                    items = new { type = "string" },
                                    description = "Optional list of suggested response options"
                                },
                                timeout = new
                                {
                                    type = "number",
                                    description = "Timeout in seconds (default: 60)"
                                }
                            },
                            required = new[] { "question" }
                        }
                    }
                }
            }
        };
    }

    private async Task<object> HandleToolCall(McpRequest request)
    {
        if (request.Params?.Arguments == null)
        {
            return CreateError(-32602, "Invalid params", request.Id);
        }

        var toolName = request.Params.Name;
        if (toolName != "ask_human")
        {
            return CreateError(-32602, $"Unknown tool: {toolName}", request.Id);
        }

        try
        {
            var args = JsonSerializer.Deserialize<HumanQuestionRequest>(request.Params.Arguments.GetValueOrDefault().GetRawText(), _jsonOptions);

            if (args == null || string.IsNullOrEmpty(args.Question))
            {
                return CreateError(-32602, "Question is required", request.Id);
            }

            var timeout = args.Timeout ?? 60;
            var response = await _humanService.AskHuman(args.Question, args.Context, args.Options, timeout);

            return new McpResponse
            {
                Jsonrpc = "2.0",
                Id = request.Id,
                Result = new ToolCallResult
                {
                    Content = new[]
                    {
                        new Content
                        {
                            Type = "text",
                            Text = response.Answer
                        }
                    },
                    IsError = response.TimedOut
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling tool call");
            return CreateError(-32603, ex.Message, request.Id);
        }
    }

    private object HandleResourcesList(McpRequest request)
    {
        return new McpResponse
        {
            Jsonrpc = "2.0",
            Id = request.Id,
            Result = new ResourcesListResult
            {
                Resources = Array.Empty<Resource>()
            }
        };
    }

    private object HandlePromptsList(McpRequest request)
    {
        return new McpResponse
        {
            Jsonrpc = "2.0",
            Id = request.Id,
            Result = new PromptsListResult
            {
                Prompts = Array.Empty<Prompt>()
            }
        };
    }

    private object CreateError(int code, string message, object? id)
    {
        return new McpErrorResponse
        {
            Jsonrpc = "2.0",
            Id = id,
            Error = new McpError
            {
                Code = code,
                Message = message
            }
        };
    }
}