using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using HumanInLoopMcpServer.Models;

namespace HumanInLoopMcpServer.Services;

public class HumanResponseService
{
    private readonly ILogger<HumanResponseService> _logger;
    private readonly ConcurrentDictionary<string, PendingQuestion> _pendingQuestions = new();
    private readonly List<WebSocket> _connectedHumans = new();
    private readonly object _lockObject = new();
    private readonly JsonSerializerOptions _jsonOptions;

    public HumanResponseService(ILogger<HumanResponseService> logger)
    {
        _logger = logger;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
    }

    public async Task<HumanResponse> AskHuman(string question, string? context = null, string[]? options = null, int timeoutSeconds = 60)
    {
        var pendingQuestion = new PendingQuestion
        {
            Question = question,
            Context = context,
            Options = options
        };

        _pendingQuestions[pendingQuestion.Id] = pendingQuestion;

        try
        {
            // Notify all connected humans about the new question
            await NotifyHumans(pendingQuestion);

            // Wait for response or timeout
            var timeoutTask = Task.Delay(TimeSpan.FromSeconds(timeoutSeconds));
            var responseTask = pendingQuestion.CompletionSource.Task;

            var completedTask = await Task.WhenAny(responseTask, timeoutTask);

            if (completedTask == timeoutTask)
            {
                _logger.LogWarning($"Question {pendingQuestion.Id} timed out after {timeoutSeconds} seconds");
                return new HumanResponse
                {
                    Answer = "No human response received within the timeout period.",
                    TimedOut = true
                };
            }

            return await responseTask;
        }
        finally
        {
            _pendingQuestions.TryRemove(pendingQuestion.Id, out _);
        }
    }

    public Task<bool> ProvideAnswer(string questionId, string answer)
    {
        if (_pendingQuestions.TryGetValue(questionId, out var question))
        {
            var response = new HumanResponse
            {
                Answer = answer,
                TimedOut = false
            };

            question.CompletionSource.SetResult(response);
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    public async Task<IResult> HandleWebSocket(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            return Results.BadRequest("WebSocket connection required");
        }

        var webSocket = await context.WebSockets.AcceptWebSocketAsync();
        await HandleHumanConnection(webSocket);
        return Results.Ok();
    }

    private async Task HandleHumanConnection(WebSocket webSocket)
    {
        lock (_lockObject)
        {
            _connectedHumans.Add(webSocket);
        }

        _logger.LogInformation("Human connected via WebSocket");

        try
        {
            // Send any pending questions to the newly connected human
            await SendPendingQuestions(webSocket);

            // Listen for responses
            await ListenForResponses(webSocket);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in human WebSocket connection");
        }
        finally
        {
            lock (_lockObject)
            {
                _connectedHumans.Remove(webSocket);
            }

            if (webSocket.State == WebSocketState.Open)
            {
                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Connection closed", CancellationToken.None);
            }

            _logger.LogInformation("Human disconnected from WebSocket");
        }
    }

    private async Task ListenForResponses(WebSocket webSocket)
    {
        var buffer = new byte[4096];

        while (webSocket.State == WebSocketState.Open)
        {
            var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);

                try
                {
                    var response = JsonSerializer.Deserialize<HumanWebSocketResponse>(json, _jsonOptions);
                    if (response != null && !string.IsNullOrEmpty(response.QuestionId) && !string.IsNullOrEmpty(response.Answer))
                    {
                        await ProvideAnswer(response.QuestionId, response.Answer);
                        _logger.LogInformation($"Received human response for question {response.QuestionId}");
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Invalid JSON received from human client");
                }
            }
            else if (result.MessageType == WebSocketMessageType.Close)
            {
                break;
            }
        }
    }

    private Task NotifyHumans(PendingQuestion question)
    {
        var message = new HumanWebSocketMessage
        {
            Type = "question",
            QuestionId = question.Id,
            Question = question.Question,
            Context = question.Context,
            Options = question.Options,
            CreatedAt = question.CreatedAt
        };

        var json = JsonSerializer.Serialize(message, _jsonOptions);
        var buffer = Encoding.UTF8.GetBytes(json);

        var deadConnections = new List<WebSocket>();

        lock (_lockObject)
        {
            foreach (var webSocket in _connectedHumans.ToList())
            {
                if (webSocket.State == WebSocketState.Open)
                {
                    try
                    {
                        _ = Task.Run(async () =>
                        {
                            try
                            {
                                await webSocket.SendAsync(
                                    new ArraySegment<byte>(buffer),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None);
                            }
                            catch (Exception ex)
                            {
                                _logger.LogWarning(ex, "Failed to send message to human client");
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to send question to human client");
                        deadConnections.Add(webSocket);
                    }
                }
                else
                {
                    deadConnections.Add(webSocket);
                }
            }

            // Remove dead connections
            foreach (var deadConnection in deadConnections)
            {
                _connectedHumans.Remove(deadConnection);
            }
        }

        return Task.CompletedTask;
    }

    private async Task SendPendingQuestions(WebSocket webSocket)
    {
        foreach (var kvp in _pendingQuestions)
        {
            var question = kvp.Value;
            var message = new HumanWebSocketMessage
            {
                Type = "question",
                QuestionId = question.Id,
                Question = question.Question,
                Context = question.Context,
                Options = question.Options,
                CreatedAt = question.CreatedAt
            };

            var json = JsonSerializer.Serialize(message, _jsonOptions);
            var buffer = Encoding.UTF8.GetBytes(json);

            try
            {
                await webSocket.SendAsync(
                    new ArraySegment<byte>(buffer),
                    WebSocketMessageType.Text,
                    true,
                    CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send pending question to human client");
                break;
            }
        }
    }

    public int ConnectedHumanCount => _connectedHumans.Count;
    public int PendingQuestionCount => _pendingQuestions.Count;
}

// WebSocket message models
public class HumanWebSocketMessage
{
    public string Type { get; set; } = "";
    public string QuestionId { get; set; } = "";
    public string Question { get; set; } = "";
    public string? Context { get; set; }
    public string[]? Options { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class HumanWebSocketResponse
{
    public string QuestionId { get; set; } = "";
    public string Answer { get; set; } = "";
}