namespace websocket.Models;

/// <summary>
/// Represents a command pill/badge in a message
/// </summary>
public class MessagePill
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = "command";
    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
}
