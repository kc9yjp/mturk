# Human-in-the-Loop MCP Server

A Model Context Protocol (MCP) server that enables AI assistants to interact with real humans in real-time for questions, advice, and decision-making.

## Features

- **Real-time Human Interaction**: AI assistants can ask questions to humans and receive responses
- **WebSocket Communication**: Low-latency bidirectional communication
- **Web Interface**: Clean, responsive HTML interface for humans to answer questions
- **MCP Protocol Compliant**: Fully implements the Model Context Protocol specification
- **Configurable Timeouts**: Set custom timeout periods for human responses
- **Context Support**: Include additional context and background information with questions

## Architecture

```
AI Assistant <-> MCP Client <-> HTTP/WebSocket <-> .NET MCP Server <-> WebSocket <-> Human Web Interface
```

## Getting Started

### Prerequisites

- .NET 8.0 or later
- Modern web browser (for human interface)

### Installation & Running

1. **Clone/Download the project**

2. **Build and run the server**:

   ```bash
   dotnet run
   ```

3. **Access the human interface**:
   Open your browser and go to: <http://localhost:5000>

4. **Configure MCP client** to connect to: <http://localhost:5000/mcp>

## Usage

### For AI Assistants (via MCP Client)

The server exposes one main tool:

#### `ask_human` Tool

Ask a human for input, advice, or decision making.

**Parameters:**

- `question` (required): The question or prompt to present to the human
- `context` (optional): Additional context or background information
- `options` (optional): Array of suggested response options
- `timeout` (optional): Timeout in seconds (default: 60)

**Example:**

```json
{
  "method": "tools/call",
  "params": {
    "name": "ask_human",
    "arguments": {
      "question": "Should we proceed with the deployment?",
      "context": "The tests are passing but there's a minor UI issue in the footer",
      "options": ["Yes, deploy now", "Wait for UI fix", "Deploy to staging first"],
      "timeout": 120
    }
  }
}
```

### For Humans

1. Open the web interface at <http://localhost:5000>
2. Keep the page open to receive questions from AI assistants
3. When questions appear, type your response and click "Send"
4. Your responses are sent back to the AI assistant in real-time

## Configuration

### VS Code MCP Configuration

Add to your VS Code `mcp.json` file:

```json
{
  "mcpServers": {
    "human-in-loop": {
      "command": "dotnet",
      "args": ["run", "--project", "path/to/HumanInLoopMcpServer.csproj"],
      "env": {
        "ASPNETCORE_URLS": "http://localhost:5000"
      }
    }
  }
}
```

### Environment Variables

- `ASPNETCORE_URLS`: Server listening address (default: <http://localhost:5000>)
- `ASPNETCORE_ENVIRONMENT`: Environment (Development, Production)

## API Endpoints

- `POST /mcp` - MCP protocol requests
- `GET /mcp` - MCP protocol WebSocket stream
- `GET /human` - Human interface WebSocket connection
- `GET /` - Human web interface

## Technical Details

### MCP Protocol Support

- **Protocol Version**: 2025-03-26
- **Capabilities**: Tools
- **Transport**: HTTP with JSON-RPC 2.0
- **Streaming**: WebSocket support for server-to-client notifications

### WebSocket Messages

Human interface receives questions in this format:

```json
{
  "type": "question",
  "questionId": "uuid",
  "question": "The question text",
  "context": "Optional context",
  "options": ["option1", "option2"],
  "createdAt": "2025-01-01T12:00:00Z"
}
```

Human responses are sent as:

```json
{
  "questionId": "uuid",
  "answer": "The human's response"
}
```

## Use Cases

- **Code Review Assistance**: Ask humans to review code changes before deployment
- **Decision Making**: Get human input on strategic or complex decisions
- **Content Moderation**: Human review of generated content
- **Quality Assurance**: Human verification of AI-generated outputs
- **Creative Input**: Get human creativity for design or content decisions
- **Ethical Review**: Human oversight for sensitive AI operations

## Troubleshooting

### Connection Issues

- Ensure the server is running on the correct port
- Check firewall settings
- Verify WebSocket connections aren't blocked

### No Questions Appearing

- Check the WebSocket connection status in the web interface
- Verify the MCP client is properly configured
- Look at server logs for any errors

### Timeouts

- Increase timeout values for complex questions
- Ensure humans are actively monitoring the interface
- Consider implementing notification systems for urgent questions

## Security Considerations

- This server is designed for trusted environments
- Consider adding authentication for production use
- Implement rate limiting for question frequency
- Review questions for sensitive information

## Contributing

This is a demonstration implementation. For production use, consider:

- Adding authentication and authorization
- Implementing persistent storage
- Adding notification systems (email, Slack, etc.)
- Enhanced error handling and logging
- Load balancing for multiple human responders

## License

MIT License - See LICENSE file for details.
