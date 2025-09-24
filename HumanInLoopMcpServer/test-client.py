#!/usr/bin/env python3
"""
Simple test client to demonstrate the Human-in-the-Loop MCP Server
"""

import json
import requests
import time

def test_mcp_server():
    """Test the MCP server functionality"""
    base_url = "http://localhost:5000"
    
    print("Testing Human-in-the-Loop MCP Server")
    print("=" * 50)
    
    # Test 1: Initialize MCP protocol
    print("\n1. Testing MCP initialization...")
    init_request = {
        "jsonrpc": "2.0",
        "id": 1,
        "method": "initialize",
        "params": {
            "protocolVersion": "2025-03-26",
            "capabilities": {
                "tools": {}
            },
            "clientInfo": {
                "name": "test-client",
                "version": "1.0.0"
            }
        }
    }
    
    response = requests.post(f"{base_url}/mcp", 
                           json=init_request,
                           headers={"Content-Type": "application/json"})
    
    if response.status_code == 200:
        result = response.json()
        print(f"✅ Initialization successful: {result}")
    else:
        print(f"❌ Initialization failed: {response.status_code} - {response.text}")
        return
    
    # Test 2: List available tools
    print("\n2. Testing tools list...")
    tools_request = {
        "jsonrpc": "2.0",
        "id": 2,
        "method": "tools/list",
        "params": {}
    }
    
    response = requests.post(f"{base_url}/mcp", 
                           json=tools_request,
                           headers={"Content-Type": "application/json"})
    
    if response.status_code == 200:
        result = response.json()
        print(f"✅ Tools list received: {result}")
        
        # Check if ask_human tool is available
        if 'result' in result and 'tools' in result['result']:
            tools = result['result']['tools']
            ask_human_tool = next((tool for tool in tools if tool['name'] == 'ask_human'), None)
            if ask_human_tool:
                print(f"✅ ask_human tool found: {ask_human_tool['description']}")
            else:
                print("❌ ask_human tool not found")
        
    else:
        print(f"❌ Tools list failed: {response.status_code} - {response.text}")
        return
    
    # Test 3: Call the ask_human tool
    print("\n3. Testing ask_human tool...")
    print("📝 This will send a question to human responders via the web interface")
    print("🌐 Open http://localhost:5000/ in your browser to respond")
    
    ask_request = {
        "jsonrpc": "2.0",
        "id": 3,
        "method": "tools/call",
        "params": {
            "name": "ask_human",
            "arguments": {
                "question": "What is the capital of France? (This is a test question from the MCP client)",
                "timeout_seconds": 30
            }
        }
    }
    
    print("⏳ Sending question to human responders...")
    print("   Question: What is the capital of France?")
    print("   Timeout: 30 seconds")
    
    response = requests.post(f"{base_url}/mcp", 
                           json=ask_request,
                           headers={"Content-Type": "application/json"})
    
    if response.status_code == 200:
        result = response.json()
        print(f"✅ Human response received: {result}")
        
        # Extract the human response
        if 'result' in result and 'content' in result['result']:
            content = result['result']['content']
            if isinstance(content, list) and len(content) > 0:
                response_text = content[0].get('text', '')
                print(f"👤 Human answered: {response_text}")
            else:
                print(f"📋 Raw response: {content}")
    else:
        print(f"❌ ask_human call failed: {response.status_code} - {response.text}")
    
    print("\n" + "=" * 50)
    print("Test completed! Check the server console for additional details.")

if __name__ == "__main__":
    try:
        test_mcp_server()
    except requests.exceptions.ConnectionError:
        print("❌ Cannot connect to MCP server. Make sure it's running on http://localhost:5000")
    except KeyboardInterrupt:
        print("\n🛑 Test interrupted by user")
    except Exception as e:
        print(f"❌ Test error: {e}")