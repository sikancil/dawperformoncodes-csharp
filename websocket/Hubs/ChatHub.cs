using Microsoft.AspNetCore.SignalR;
using websocket.AI;
using websocket.Models;
using System.Security.Cryptography;
using System.Text.Json;

namespace websocket.Hubs;

/// <summary>
/// SignalR Hub for real-time chat functionality.
/// Supports broadcast messaging, private messaging, room-based group messaging, and AI chat.
/// </summary>
public class ChatHub : Hub
{
    private readonly ILogger<ChatHub> _logger;
    private readonly AIService _aiService;
    private readonly MCPClientService _mcpClient;
    private static readonly Dictionary<string, string> _connectedUsers = new();

    public ChatHub(ILogger<ChatHub> logger, AIService aiService, MCPClientService mcpClient)
    {
        _logger = logger;
        _aiService = aiService;
        _mcpClient = mcpClient;

        // Subscribe to MCP status changes for proactive broadcasting
        _mcpClient.StatusChanged += OnMcpStatusChanged;
    }

    /// <summary>
    /// Called when a new client connects to the hub.
    /// Pass username via query string: /chathub?username=John
    /// </summary>
    public override async Task OnConnectedAsync()
    {
        var username = Context.GetHttpContext()?.Request.Query["username"].ToString();
        if (!string.IsNullOrEmpty(username))
        {
            _connectedUsers[Context.ConnectionId] = username!;
            await Clients.Others.SendAsync("UserJoined", username);
            await SendConnectedUsers();
        }

        // Send current MCP status to the newly connected client
        await SendCurrentMcpStatusToClient();

        _logger.LogInformation("Client connected: {ConnectionId}", Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    /// <summary>
    /// Called when a client disconnects from the hub.
    /// </summary>
    /// <param name="exception">Exception if disconnection was due to an error</param>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (_connectedUsers.TryGetValue(Context.ConnectionId, out var username))
        {
            _connectedUsers.Remove(Context.ConnectionId);
            await Clients.Others.SendAsync("UserLeft", username);
            await SendConnectedUsers();
        }

        _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Broadcast a message to ALL connected clients.
    /// Client receives via "ReceiveMessage" event.
    /// </summary>
    /// <param name="username">Sender's username</param>
    /// <param name="message">Message content</param>
    /// <param name="pills">Optional command pills/badges</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("SendMessage", "John", "Hello everyone!");
    /// </example>
    public async Task SendMessage(string username, string message, List<MessagePill>? pills = null)
    {
        _logger.LogInformation("Message from {Username}: {Message}", username, message);
        await Clients.All.SendAsync("ReceiveMessage", username, message, pills ?? new List<MessagePill>());
    }

    /// <summary>
    /// Send a private message to a specific user.
    /// Both sender and receiver receive the message via "ReceivePrivateMessage" event.
    /// </summary>
    /// <param name="toUser">Recipient's username</param>
    /// <param name="fromUser">Sender's username</param>
    /// <param name="message">Message content</param>
    /// <param name="pills">Optional command pills/badges</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("SendPrivateMessage", "Alice", "John", "Hey Alice!");
    /// </example>
    public async Task SendPrivateMessage(string toUser, string fromUser, string message, List<MessagePill>? pills = null)
    {
        var connectionId = _connectedUsers.FirstOrDefault(x => x.Value == toUser).Key;
        if (!string.IsNullOrEmpty(connectionId))
        {
            // Serialize pills to JSON for reliable transmission (using camelCase to match TypeScript/Vue expectations)
            var pillsJson = System.Text.Json.JsonSerializer.Serialize(pills ?? new List<MessagePill>(), new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            });

            await Clients.Client(connectionId).SendAsync("ReceivePrivateMessage", fromUser, message, pillsJson);
            await Clients.Caller.SendAsync("ReceivePrivateMessage", fromUser, message, pillsJson);
        }
    }

    /// <summary>
    /// Add the current connection to a group (room).
    /// Other room members receive "UserJoinedRoom" event.
    /// </summary>
    /// <param name="roomName">Room name to join</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("JoinRoom", "general");
    /// </example>
    public async Task JoinRoom(string roomName)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, roomName);
        await Clients.OthersInGroup(roomName).SendAsync("UserJoinedRoom", _connectedUsers[Context.ConnectionId], roomName);
        _logger.LogInformation("User {ConnectionId} joined room: {RoomName}", Context.ConnectionId, roomName);
    }

    /// <summary>
    /// Remove the current connection from a group (room).
    /// Other room members receive "UserLeftRoom" event.
    /// </summary>
    /// <param name="roomName">Room name to leave</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("LeaveRoom", "general");
    /// </example>
    public async Task LeaveRoom(string roomName)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomName);
        await Clients.OthersInGroup(roomName).SendAsync("UserLeftRoom", _connectedUsers[Context.ConnectionId], roomName);
        _logger.LogInformation("User {ConnectionId} left room: {RoomName}", Context.ConnectionId, roomName);
    }

    /// <summary>
    /// Send a message to all members of a specific room.
    /// Room members receive via "ReceiveRoomMessage" event.
    /// </summary>
    /// <param name="roomName">Target room name</param>
    /// <param name="username">Sender's username</param>
    /// <param name="message">Message content</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("SendRoomMessage", "general", "John", "Hello room!");
    /// </example>
    public async Task SendRoomMessage(string roomName, string username, string message)
    {
        await Clients.Group(roomName).SendAsync("ReceiveRoomMessage", roomName, username, message);
        _logger.LogInformation("Room {RoomName} message from {Username}: {Message}", roomName, username, message);
    }

    /// <summary>
    /// Send a typing indicator to all other connected users.
    /// Users receive via "UserTyping" event.
    /// </summary>
    /// <param name="username">Username who is typing</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("Typing", "John");
    /// </example>
    public async Task Typing(string username)
    {
        await Clients.Others.SendAsync("UserTyping", username);
    }

    /// <summary>
    /// Send the current list of connected users to all clients.
    /// Clients receive via "ConnectedUsers" event.
    /// </summary>
    private async Task SendConnectedUsers()
    {
        await Clients.All.SendAsync("ConnectedUsers", _connectedUsers.Values.ToList());
    }

    /// <summary>
    /// Handle MCP status changes and broadcast to all connected clients.
    /// This ensures proactive status updates without requiring an AI request.
    /// Called automatically when MCPClientService status changes.
    /// </summary>
    private async void OnMcpStatusChanged(MCPStatus status, MCPHealthStatus healthStatus)
    {
        _logger.LogInformation("MCP Status changed: {Status} - Broadcasting to clients", status);

        try
        {
            // Serialize health status to JSON for transmission
            var healthJson = JsonSerializer.Serialize(healthStatus, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            // Broadcast appropriate event based on status
            switch (status)
            {
                case MCPStatus.Connected:
                    await Clients.All.SendAsync("ai_mcp_connected", "System", Guid.Empty.ToString(), healthJson);
                    break;

                case MCPStatus.Connecting:
                    await Clients.All.SendAsync("ai_mcp_connecting", "System", Guid.Empty.ToString(), healthJson);
                    break;

                case MCPStatus.Disconnected:
                    await Clients.All.SendAsync("ai_mcp_disconnected", "System", Guid.Empty.ToString(), healthJson);
                    break;

                case MCPStatus.Failed:
                    await Clients.All.SendAsync("ai_mcp_disconnected", "System", Guid.Empty.ToString(), healthJson);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to broadcast MCP status change to clients");
        }
    }

    /// <summary>
    /// Send the current MCP status to the calling client.
    /// Called when a client connects to ensure they receive the current status.
    /// </summary>
    private async Task SendCurrentMcpStatusToClient()
    {
        try
        {
            // Small delay to ensure client is ready to receive events
            await Task.Delay(100);

            var healthStatus = await _mcpClient.CheckHealthAsync();

            var healthJson = JsonSerializer.Serialize(healthStatus, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            // Send appropriate event based on current status
            switch (healthStatus.Status)
            {
                case MCPStatus.Connected:
                    await Clients.Caller.SendAsync("ai_mcp_connected", "System", Guid.Empty.ToString(), healthJson);
                    break;

                case MCPStatus.Connecting:
                    await Clients.Caller.SendAsync("ai_mcp_connecting", "System", Guid.Empty.ToString(), healthJson);
                    break;

                case MCPStatus.Disconnected:
                case MCPStatus.Failed:
                    await Clients.Caller.SendAsync("ai_mcp_disconnected", "System", Guid.Empty.ToString(), healthJson);
                    break;
            }

            _logger.LogInformation("Sent current MCP status to client: {Status} - {Message}", healthStatus.Status, healthStatus.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send current MCP status to client");
        }
    }

    /// <summary>
    /// Send an AI chat message and stream the response with structured events.
    /// Events: ReceiveMessage, AIToolCall, AIToolResult, AIToolError, AIResponseStart, AIResponseToken, AIResponseComplete
    /// All AI-related events now include a message_id for correlation.
    /// </summary>
    /// <param name="username">Sender's username</param>
    /// <param name="message">Message content</param>
    /// <param name="pills">Optional command pills/badges</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("SendAIMessage", "John", "What products do you have?");
    /// </example>
    public async Task SendAIMessage(string username, string message, List<MessagePill>? pills = null)
    {
        _logger.LogInformation("SendAIMessage received - User: {User}, Message: {Message}, Pills: {Pills}", username, message, pills != null ? $"{pills.Count} pills" : "null");

        // Serialize pills to JSON for reliable transmission (using camelCase to match TypeScript/Vue expectations)
        var pillsJson = System.Text.Json.JsonSerializer.Serialize(pills ?? new List<MessagePill>(), new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });

        // Broadcast the user message to all clients (include pills as JSON string)
        await Clients.All.SendAsync("receivemessage", username, message, pillsJson);

        // Get the user's username
        var user = _connectedUsers.GetValueOrDefault(Context.ConnectionId, username);

        _logger.LogInformation("AI message from {Username}: {Message}", user, message);

        // Generate unique message_id for this AI response session
        var messageId = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

        _logger.LogInformation("Generated message_id {MessageId} for AI request from {Username}", messageId, user);

        // Stream AI response with structured events (all include message_id)
        await foreach (var aiEvent in _aiService.StreamResponseAsync(user, message, messageId, Context.ConnectionAborted))
        {
            switch (aiEvent.Type)
            {
                case AIEventType.ToolCall:
                    // DEPRECATED: Legacy event (use ToolCallStart/ToolCallComplete)
                    await Clients.All.SendAsync("ai_tool_call", user, aiEvent.MessageId, aiEvent.ToolName ?? "unknown", aiEvent.Content);
                    break;

                case AIEventType.ToolCallStart:
                    // Tool execution starting with metadata
                    await Clients.All.SendAsync("ai_tool_call_start", user, aiEvent.MessageId, aiEvent.ToolName ?? "unknown", aiEvent.StructuredData ?? "{}");
                    break;

                case AIEventType.ToolCallComplete:
                    // Tool execution completed with result
                    await Clients.All.SendAsync("ai_tool_call_complete", user, aiEvent.MessageId, aiEvent.ToolName ?? "unknown", aiEvent.StructuredData ?? "{}");
                    break;

                case AIEventType.TurnStart:
                    // Turn starting (for grouping tools)
                    await Clients.All.SendAsync("ai_turn_start", user, aiEvent.MessageId, aiEvent.StructuredData ?? "{}");
                    break;

                case AIEventType.TurnComplete:
                    // Turn completed
                    await Clients.All.SendAsync("ai_turn_complete", user, aiEvent.MessageId, aiEvent.StructuredData ?? "{}");
                    break;

                case AIEventType.ToolError:
                    await Clients.All.SendAsync("ai_tool_error", user, aiEvent.MessageId, aiEvent.Content);
                    break;

                case AIEventType.StartResponse:
                    await Clients.All.SendAsync("ai_response_start", user, aiEvent.MessageId);
                    break;

                case AIEventType.Token:
                    await Clients.All.SendAsync("ai_response_token", user, aiEvent.MessageId, aiEvent.Content);
                    break;

                case AIEventType.EndResponse:
                    await Clients.All.SendAsync("ai_response_complete", user, aiEvent.MessageId);
                    break;

                case AIEventType.MCPStatus:
                    // MCP server status update (for frontend display)
                    await Clients.All.SendAsync("ai_mcp_status", user, aiEvent.MessageId, aiEvent.Content ?? "{}");
                    break;

                case AIEventType.MCPConnecting:
                    // MCP server connecting (retry in progress)
                    await Clients.All.SendAsync("ai_mcp_connecting", user, aiEvent.MessageId, aiEvent.Content ?? "{}");
                    break;

                case AIEventType.MCPConnected:
                    // MCP server connected and ready
                    await Clients.All.SendAsync("ai_mcp_connected", user, aiEvent.MessageId, aiEvent.Content ?? "{}");
                    break;

                case AIEventType.MCPDisconnected:
                    // MCP server disconnected (graceful degradation mode)
                    await Clients.All.SendAsync("ai_mcp_disconnected", user, aiEvent.MessageId, aiEvent.Content ?? "{}");
                    break;
            }
        }
    }

    /// <summary>
    /// Display help information for all available commands.
    /// Caller receives result via "AICommandResult" event.
    /// </summary>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("ProcessAICommand", "/help");
    /// </example>
    public async Task HelpCommand()
    {
        var user = _connectedUsers.GetValueOrDefault(Context.ConnectionId, "Unknown");
        _logger.LogInformation("Help command requested by {Username}", user);

        var helpText = """
            📋 Available Commands:

            /help
                Show this help message

            /ai ask <query>
                Ask AI a question (supports tool calling)

            /ai read [count]
                Read recent messages (default: 10)

            /ai summary [count]
                Get conversation summary (default: 20)

            /broadcast <message>
                Broadcast message to all users

            /tell <user> <message>
                Send private message to a user

            💡 Tip: Regular messages (without /) are broadcast to all users automatically.
            """;

        await Clients.Caller.SendAsync("AICommandResult", helpText);
    }

    /// <summary>
    /// Process an AI command like /ai read, /ai summary, /ai trigger, /ai tools, or /help.
    /// Caller receives result via "AICommandResult" event.
    /// </summary>
    /// <param name="command">AI command (e.g., "/ai tools", "/help")</param>
    /// <param name="pills">Optional command pills/badges</param>
    /// <returns>Task</returns>
    /// <example>
    /// connection.invoke("ProcessAICommand", "/ai tools");
    /// </example>
    public async Task ProcessAICommand(string command, List<MessagePill>? pills = null)
    {
        var user = _connectedUsers.GetValueOrDefault(Context.ConnectionId, "Unknown");
        _logger.LogInformation("AI command from {Username}: {Command}", user, command);

        // Handle /help command
        if (command.Trim().Equals("/help", StringComparison.OrdinalIgnoreCase))
        {
            await HelpCommand();
            return;
        }

        var result = await _aiService.ProcessCommandAsync(command, "", Context.ConnectionAborted);
        await Clients.Caller.SendAsync("AICommandResult", result);
    }

    /// <summary>
    /// Cleanup when hub is disposed - unsubscribe from MCP status events.
    /// </summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // Unsubscribe from MCP status changes to prevent memory leaks
            _mcpClient.StatusChanged -= OnMcpStatusChanged;
        }
        base.Dispose(disposing);
    }
}
