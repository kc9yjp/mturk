# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

This is a **Human-in-the-Loop MCP Server** — a .NET 9 ASP.NET Core application that implements the [Model Context Protocol (MCP)](https://modelcontextprotocol.io/) to allow AI assistants to pause and ask real humans questions, then receive responses in real time via a browser-based web interface.

## Build & Run Commands

All commands should be run from the `HumanInLoopMcpServer/` directory or by passing the project path:

```bash
# Build
dotnet build HumanInLoopMcpServer/HumanInLoopMcpServer.csproj

# Run (requires VALID_API_KEY env var)
VALID_API_KEY=your-key dotnet run --project HumanInLoopMcpServer/HumanInLoopMcpServer.csproj

# Run test client (requires Python + requests; server must be running)
pip install -r HumanInLoopMcpServer/requirements.txt
python HumanInLoopMcpServer/test-client.py
```

The server binds to `http://localhost:5000` by default. Override with `ASPNETCORE_URLS`.

## Architecture

```
AI Client → POST /mcp (JSON-RPC 2.0) → McpServer → HumanResponseService → WebSocket /human → Browser UI
```

### Key Components

- **`Program.cs`** — Wires up the ASP.NET Core pipeline. Registers `HumanResponseService` and `McpServer` as singletons, configures CORS and WebSockets, and maps all routes.
- **`McpServer.cs`** — Handles incoming MCP JSON-RPC requests (`initialize`, `tools/list`, `tools/call`, `resources/list`, `prompts/list`). Only one tool is exposed: `ask_human`.
- **`Services/HumanResponseService.cs`** — Core service. Manages a `ConcurrentDictionary` of `PendingQuestion` objects (each with a `TaskCompletionSource`), a list of connected human WebSocket clients, and the `AskHuman` method that blocks (async) until a human responds or a timeout occurs.
- **`Models/McpModels.cs`** — All data transfer objects: MCP protocol types (`McpRequest`, `McpResponse`, `McpErrorResponse`), domain types (`PendingQuestion`, `HumanResponse`, `HumanQuestionRequest`), and result envelope types.
- **`HtmlInterface.cs`** — Inline HTML/JS for the human-facing browser UI, served at `/`. The page connects via WebSocket (`/human`), displays incoming questions, and sends answers back as `{ questionId, answer }` JSON.

### Request Lifecycle for `ask_human`

1. AI client POSTs a `tools/call` JSON-RPC request to `/mcp` with `X-API-KEY` header.
2. `McpServer.HandleToolCall` deserializes the arguments and calls `HumanResponseService.AskHuman`.
3. `AskHuman` creates a `PendingQuestion` (with a `TaskCompletionSource`), broadcasts it as a WebSocket message to all connected browser clients, then awaits completion or timeout.
4. A human types an answer in the browser; JavaScript sends `{ questionId, answer }` over the WebSocket.
5. `HumanResponseService.ListenForResponses` receives the message, calls `ProvideAnswer`, which resolves the `TaskCompletionSource`.
6. `AskHuman` returns the `HumanResponse`; `McpServer` wraps it in a `ToolCallResult` and returns it to the AI client.

## Authentication

All requests to `/mcp` require the `X-API-KEY` header. The valid key is set via the `VALID_API_KEY` environment variable. The server returns `500` on startup if this variable is unset, and `401` for any `/mcp` request with a missing or incorrect key. The `/human` WebSocket endpoint and `/` HTML page are unauthenticated.

## MCP Protocol Details

- **Protocol version**: `2025-03-26`
- **Transport**: HTTP POST for requests (`/mcp`), WebSocket GET for streaming (`/mcp` upgrade)
- **Serialization**: `System.Text.Json` with camelCase naming and null-value omission
- The `resources/list` and `prompts/list` methods return empty arrays (stubs for protocol compliance)

## MCP Client Configuration

The `mcp.json` at the repo root configures the server for use as an MCP client tool:

```json
{
  "servers": {
    "human-in-loop": {
      "command": "dotnet",
      "args": ["run", "--project", "./HumanInLoopMcpServer/HumanInLoopMcpServer.csproj"],
      "env": { "ASPNETCORE_URLS": "http://localhost:5000" }
    }
  }
}
```

Note: the `mcp.json` file currently has a syntax error (double-nested `{}`); the outer brace is extraneous.
