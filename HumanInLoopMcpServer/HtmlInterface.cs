namespace HumanInLoopMcpServer;

public static class HtmlInterface
{
    public static string GetHtml()
    {
        return """
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>Human-in-the-Loop MCP Server</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            max-width: 1200px;
            margin: 0 auto;
            padding: 20px;
            background-color: #f5f5f5;
        }
        .header {
            text-align: center;
            margin-bottom: 30px;
            padding: 20px;
            background: white;
            border-radius: 8px;
            box-shadow: 0 2px 4px rgba(0,0,0,0.1);
        }
        .status {
            padding: 15px;
            margin-bottom: 20px;
            border-radius: 8px;
            background: white;
            box-shadow: 0 2px 4px rgba(0,0,0,0.1);
        }
        .status.connected {
            border-left: 4px solid #28a745;
        }
        .status.disconnected {
            border-left: 4px solid #dc3545;
        }
        .questions-container {
            background: white;
            border-radius: 8px;
            box-shadow: 0 2px 4px rgba(0,0,0,0.1);
            padding: 20px;
            margin-bottom: 20px;
        }
        .question-item {
            border: 2px solid #007bff;
            border-radius: 8px;
            padding: 20px;
            margin-bottom: 20px;
            background: #e3f2fd;
        }
        .question-text {
            font-size: 18px;
            font-weight: 500;
            margin-bottom: 10px;
            color: #333;
        }
        .question-context {
            color: #666;
            margin-bottom: 15px;
            font-style: italic;
        }
        .answer-form {
            display: flex;
            gap: 10px;
            margin-top: 15px;
        }
        .answer-input {
            flex: 1;
            padding: 10px;
            border: 1px solid #ddd;
            border-radius: 4px;
            font-size: 16px;
        }
        .submit-button {
            padding: 10px 20px;
            background: #28a745;
            color: white;
            border: none;
            border-radius: 4px;
            cursor: pointer;
            font-size: 16px;
        }
        .submit-button:hover {
            background: #218838;
        }
        .no-questions {
            text-align: center;
            color: #666;
            font-style: italic;
            padding: 40px;
        }
        .instructions {
            background: #fff3cd;
            border: 1px solid #ffeaa7;
            border-radius: 8px;
            padding: 15px;
            margin-bottom: 20px;
        }
    </style>
</head>
<body>
    <div class="header">
        <h1>🤝 Human-in-the-Loop MCP Server</h1>
        <p>AI assistants can ask you questions and receive real-time responses through this interface.</p>
    </div>

    <div class="status disconnected" id="status">
        <strong>Status:</strong> <span id="status-text">Disconnected</span>
        <span id="stats"></span>
    </div>

    <div class="instructions">
        <h3>📋 Instructions</h3>
        <ul>
            <li>Keep this page open to receive questions from AI assistants</li>
            <li>Questions will appear below in real-time</li>
            <li>Type your response in the text box</li>
            <li>Your responses help AI assistants make better decisions</li>
        </ul>
    </div>

    <div class="questions-container">
        <h2>📬 Incoming Questions</h2>
        <div id="questions">
            <div class="no-questions">
                Waiting for questions from AI assistants...
            </div>
        </div>
    </div>

    <script>
        let ws = null;
        const pendingQuestions = new Map();

        function connect() {
            const protocol = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
            ws = new WebSocket(`${protocol}//${window.location.host}/human`);
            
            ws.onopen = function() {
                updateStatus(true);
                console.log('Connected to WebSocket');
            };
            
            ws.onmessage = function(event) {
                const data = JSON.parse(event.data);
                if (data.type === 'question') {
                    addQuestion(data);
                }
            };
            
            ws.onclose = function() {
                updateStatus(false);
                setTimeout(connect, 5000);
            };
        }

        function updateStatus(connected) {
            const statusEl = document.getElementById('status');
            const statusTextEl = document.getElementById('status-text');
            
            statusEl.className = `status ${connected ? 'connected' : 'disconnected'}`;
            statusTextEl.textContent = connected ? 'Connected' : 'Disconnected';
        }

        function addQuestion(questionData) {
            pendingQuestions.set(questionData.questionId, questionData);
            renderQuestions();
        }

        function renderQuestions() {
            const questionsEl = document.getElementById('questions');
            
            if (pendingQuestions.size === 0) {
                questionsEl.innerHTML = '<div class="no-questions">Waiting for questions from AI assistants...</div>';
                return;
            }

            let html = '';
            pendingQuestions.forEach((q, id) => {
                html += `
                    <div class="question-item" id="question-${id}">
                        <div class="question-text">${escapeHtml(q.question)}</div>
                        ${q.context ? `<div class="question-context">${escapeHtml(q.context)}</div>` : ''}
                        <div class="answer-form">
                            <input type="text" class="answer-input" id="answer-${id}" placeholder="Type your response...">
                            <button class="submit-button" onclick="submitAnswer('${id}')">Send</button>
                        </div>
                    </div>
                `;
            });
            
            questionsEl.innerHTML = html;
        }

        function submitAnswer(questionId) {
            const answerInput = document.getElementById(`answer-${questionId}`);
            const answer = answerInput.value.trim();
            
            if (!answer) return;

            if (ws && ws.readyState === WebSocket.OPEN) {
                ws.send(JSON.stringify({
                    questionId: questionId,
                    answer: answer
                }));
                
                pendingQuestions.delete(questionId);
                renderQuestions();
            }
        }

        function escapeHtml(text) {
            const div = document.createElement('div');
            div.textContent = text;
            return div.innerHTML;
        }

        connect();
    </script>
</body>
</html>
""";
    }
}