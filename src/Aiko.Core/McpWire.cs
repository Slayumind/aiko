using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Aiko.Core;

/// One property of the input schema of a tool.
public sealed record McpProperty(
    string Name,
    string Type,
    string Description,
    IReadOnlyList<string>? Enum = null,
    string? ItemType = null,
    int? MaxItems = null);

/// A tool as tools/list shows it. AlwaysLoad keeps Claude Code from deferring it: a deferred tool
/// costs the model a search before the first call.
public sealed record McpTool(
    string Name,
    string Description,
    IReadOnlyList<McpProperty> Properties,
    IReadOnlyList<string> Required,
    bool AlwaysLoad = false,
    bool ReadOnly = false);

/// The JSON-RPC lines of an MCP server over stdio, one message per line. The memory server and
/// the Office server both write their answers here, so the shapes Claude Code reads are the same.
public static class McpWire
{
    /// The protocol we answer with when the client names none.
    public const string DefaultProtocol = "2025-06-18";

    public const int ParseError = -32700;

    public const int MethodNotFound = -32601;

    /// A parsed request: the id as raw JSON, the method and the params. Id is null for a
    /// notification, which gets no answer.
    public sealed record Request(string? Id, string? Method, JsonElement Params);

    /// Null when the line is not a JSON object: the caller answers with ParseErrorLine.
    public static Request? Parse(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var parameters = root.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object ? p.Clone() : default;
            var id = root.TryGetProperty("id", out var idElement) ? idElement.GetRawText() : null;
            return new Request(id, Text(root, "method"), parameters);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string ParseErrorLine() => Error("null", ParseError, "Parse error");

    /// The arguments of a tools/call, or an undefined element when there are none.
    public static JsonElement Arguments(JsonElement parameters) =>
        parameters.ValueKind == JsonValueKind.Object
        && parameters.TryGetProperty("arguments", out var a) && a.ValueKind == JsonValueKind.Object
            ? a
            : default;

    public static void WriteHello(Utf8JsonWriter writer, JsonElement parameters, string name, string version)
    {
        writer.WriteString("protocolVersion", Text(parameters, "protocolVersion") ?? DefaultProtocol);
        writer.WriteStartObject("capabilities");
        writer.WriteStartObject("tools");
        writer.WriteEndObject();
        writer.WriteEndObject();
        writer.WriteStartObject("serverInfo");
        writer.WriteString("name", name);
        writer.WriteString("version", version);
        writer.WriteEndObject();
    }

    public static void WriteTools(Utf8JsonWriter writer, IEnumerable<McpTool> tools)
    {
        writer.WriteStartArray("tools");
        foreach (var tool in tools)
        {
            WriteTool(writer, tool);
        }

        writer.WriteEndArray();
    }

    public static void WriteToolText(Utf8JsonWriter writer, string text, bool isError)
    {
        writer.WriteStartArray("content");
        writer.WriteStartObject();
        writer.WriteString("type", "text");
        writer.WriteString("text", text);
        writer.WriteEndObject();
        writer.WriteEndArray();
        writer.WriteBoolean("isError", isError);
    }

    public static string ToolResult(string id, string text, bool isError) =>
        Result(id, w => WriteToolText(w, text, isError));

    /// A tool result that says the call failed, for the request in this line. Null when the line
    /// is not a request, so there is nobody to answer.
    public static string? ToolFailure(string line, string text) =>
        Parse(line) is { Id: { } id } ? ToolResult(id, text, isError: true) : null;

    public static string Result(string id, Action<Utf8JsonWriter> body) => Message(id, writer =>
    {
        writer.WriteStartObject("result");
        body(writer);
        writer.WriteEndObject();
    });

    public static string Error(string id, int code, string message) => Message(id, writer =>
    {
        writer.WriteStartObject("error");
        writer.WriteNumber("code", code);
        writer.WriteString("message", message);
        writer.WriteEndObject();
    });

    public static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static bool? Flag(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null,
            }
            : null;

    public static IReadOnlyList<string>? Strings(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()!)
                .ToList()
            : null;

    private static void WriteTool(Utf8JsonWriter writer, McpTool tool)
    {
        writer.WriteStartObject();
        writer.WriteString("name", tool.Name);
        writer.WriteString("description", tool.Description);
        writer.WriteStartObject("inputSchema");
        writer.WriteString("type", "object");
        writer.WriteStartObject("properties");
        foreach (var property in tool.Properties)
        {
            WriteProperty(writer, property);
        }

        writer.WriteEndObject();
        writer.WriteStartArray("required");
        foreach (var name in tool.Required)
        {
            writer.WriteStringValue(name);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();

        // Claude Code runs a tool in plan mode only when it says it only reads (D-544).
        if (tool.ReadOnly)
        {
            writer.WriteStartObject("annotations");
            writer.WriteBoolean("readOnlyHint", true);
            writer.WriteEndObject();
        }

        if (tool.AlwaysLoad)
        {
            writer.WriteStartObject("_meta");
            writer.WriteBoolean("anthropic/alwaysLoad", true);
            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    private static void WriteProperty(Utf8JsonWriter writer, McpProperty property)
    {
        writer.WriteStartObject(property.Name);
        writer.WriteString("type", property.Type);
        writer.WriteString("description", property.Description);
        if (property.Enum is { } values)
        {
            writer.WriteStartArray("enum");
            foreach (var value in values)
            {
                writer.WriteStringValue(value);
            }

            writer.WriteEndArray();
        }

        if (property.ItemType is { } itemType)
        {
            writer.WriteStartObject("items");
            writer.WriteString("type", itemType);
            writer.WriteEndObject();
        }

        if (property.MaxItems is { } max)
        {
            writer.WriteNumber("maxItems", max);
        }

        writer.WriteEndObject();
    }

    /// The id goes back exactly as it came: a number stays a number, a string stays a string.
    private static string Message(string id, Action<Utf8JsonWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteString("jsonrpc", "2.0");
            writer.WritePropertyName("id");
            writer.WriteRawValue(id);
            body(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// One line per message, and Cyrillic stays readable in the replies the model reads.
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
