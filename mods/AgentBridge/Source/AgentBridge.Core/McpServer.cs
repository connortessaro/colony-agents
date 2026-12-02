using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace AgentBridge.Core
{
    public static class ProtocolVersions
    {
        public const string Stateless = "2026-07-28";
        public static readonly IReadOnlyList<string> Handshake = new[] { "2025-11-25", "2025-06-18" };
        public static readonly IReadOnlyList<string> Supported = new[] { Stateless }.Concat(Handshake).ToList();
    }

    public static class JsonRpcCode
    {
        public const int ParseError = -32700;
        public const int InvalidRequest = -32600;
        public const int MethodNotFound = -32601;
        public const int InvalidParams = -32602;
        public const int HeaderMismatch = -32020;
        public const int UnsupportedProtocolVersion = -32022;
    }

    public sealed class HttpCall
    {
        public HttpCall(string method, string path, IDictionary<string, string> headers, string body)
        {
            Method = method;
            Path = path;
            Headers = new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase);
            Body = body;
        }

        public string Method { get; }

        public string Path { get; }

        public Dictionary<string, string> Headers { get; }

        public string Body { get; }

        public string? Header(string name) => Headers.TryGetValue(name, out string? value) ? value : null;
    }

    public sealed class HttpAnswer
    {
        public HttpAnswer(int status, Json? body)
        {
            Status = status;
            Body = body;
        }

        public int Status { get; }

        public Json? Body { get; }
    }

    public sealed class McpServer
    {
        public const string ServerName = "agentbridge";
        public const string Path = "/mcp";
        public const string MetaVersionKey = "io.modelcontextprotocol/protocolVersion";
        public const string MetaCapabilitiesKey = "io.modelcontextprotocol/clientCapabilities";
        public const string MetaServerInfoKey = "io.modelcontextprotocol/serverInfo";

        private const string Instructions =
            "Agent Bridge connects an agent to RimWorld. Call snapshot to look at the colony. "
            + "Time runs only inside advance, which pauses the game when a stop condition fires. Every reply carries the clock stamp.";

        private readonly WorkQueue queue;
        private readonly IGame game;
        private readonly TimeSpan takeLimit;

        public McpServer(WorkQueue queue, IGame game, TimeSpan takeLimit)
        {
            this.queue = queue;
            this.game = game;
            this.takeLimit = takeLimit;
        }

        public HttpAnswer Handle(HttpCall call)
        {
            if (call.Path.TrimEnd('/') != Path)
            {
                return new HttpAnswer(404, null);
            }
            if (!OriginIsLocal(call.Header("Origin")))
            {
                return new HttpAnswer(403, Error(Json.Null, JsonRpcCode.InvalidRequest, "Origin " + call.Header("Origin") + " may not call this server."));
            }
            if (call.Method != "POST")
            {
                return new HttpAnswer(405, null);
            }
            Json message;
            try
            {
                message = JsonReader.Parse(call.Body);
            }
            catch (JsonParseError error)
            {
                return new HttpAnswer(400, Error(Json.Null, JsonRpcCode.ParseError, "Parse error: " + error.Message));
            }
            if (message.Kind != JsonKind.Object)
            {
                return new HttpAnswer(400, Error(Json.Null, JsonRpcCode.InvalidRequest, "Send one JSON-RPC object per POST. Batches are not accepted."));
            }
            Json? method = message.Get("method");
            Json? id = message.Get("id");
            if (method == null)
            {
                bool isResponse = id != null && (message.Has("result") || message.Has("error"));
                return isResponse ? new HttpAnswer(202, null) : new HttpAnswer(400, Error(Json.Null, JsonRpcCode.InvalidRequest, "The message has no method."));
            }
            if (method.Kind != JsonKind.Text || message.TextOrNull("jsonrpc") != "2.0")
            {
                return new HttpAnswer(400, Error(id ?? Json.Null, JsonRpcCode.InvalidRequest, "A request needs \"jsonrpc\": \"2.0\" and a string method."));
            }
            if (id == null)
            {
                return new HttpAnswer(202, null);
            }
            if (id.Kind != JsonKind.Text && id.Kind != JsonKind.Number)
            {
                return new HttpAnswer(400, Error(Json.Null, JsonRpcCode.InvalidRequest, "The id must be a string or a number."));
            }
            Json parameters = message.Get("params") ?? Json.Object();
            if (parameters.Kind != JsonKind.Object)
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.InvalidParams, "params must be an object."));
            }
            if (method.AsText == "initialize")
            {
                return Initialize(id, parameters);
            }
            Json? meta = parameters.Get("_meta");
            if (meta != null && meta.Has(MetaVersionKey))
            {
                return Stateless(call, id, method.AsText, parameters, meta);
            }
            return Handshake(call, id, method.AsText, parameters);
        }

        public static bool OriginIsLocal(string? origin)
        {
            if (origin == null)
            {
                return true;
            }
            if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri))
            {
                return false;
            }
            bool webScheme = uri.Scheme == "http" || uri.Scheme == "https";
            string host = uri.Host.Trim('[', ']');
            return webScheme && (host == "localhost" || host == "127.0.0.1" || host == "::1");
        }

        private HttpAnswer Initialize(Json id, Json parameters)
        {
            string? requested = parameters.TextOrNull("protocolVersion");
            if (requested == null)
            {
                return new HttpAnswer(200, Error(id, JsonRpcCode.InvalidParams, "initialize needs params.protocolVersion as a string."));
            }
            string chosen = ProtocolVersions.Handshake.Contains(requested) ? requested : ProtocolVersions.Handshake[0];
            Json result = Json.Object(
                ("protocolVersion", chosen),
                ("capabilities", Capabilities()),
                ("serverInfo", ServerInfo()),
                ("instructions", Instructions));
            return new HttpAnswer(200, Result(id, result));
        }

        private HttpAnswer Handshake(HttpCall call, Json id, string method, Json parameters)
        {
            string? version = call.Header("MCP-Protocol-Version");
            if (version == ProtocolVersions.Stateless)
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.InvalidParams, "A " + ProtocolVersions.Stateless + " request needs params._meta[\"" + MetaVersionKey + "\"]."));
            }
            if (version != null && !ProtocolVersions.Handshake.Contains(version))
            {
                return new HttpAnswer(400, UnsupportedVersion(id, version));
            }
            switch (method)
            {
                case "ping":
                    return new HttpAnswer(200, Result(id, Json.Object()));
                case "tools/list":
                    return new HttpAnswer(200, Result(id, Json.Object(("tools", ToolList()))));
                case "tools/call":
                    return CallTool(id, parameters, result => result);
                default:
                    return new HttpAnswer(200, Error(id, JsonRpcCode.MethodNotFound, "Method not found: " + method));
            }
        }

        private HttpAnswer Stateless(HttpCall call, Json id, string method, Json parameters, Json meta)
        {
            Json requested = meta.Get(MetaVersionKey)!;
            if (requested.Kind != JsonKind.Text)
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.InvalidParams, "_meta[\"" + MetaVersionKey + "\"] must be a string."));
            }
            string? header = call.Header("MCP-Protocol-Version");
            if (header == null)
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.HeaderMismatch, "Missing MCP-Protocol-Version header."));
            }
            if (header != requested.AsText)
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.HeaderMismatch, "Header mismatch: MCP-Protocol-Version header value '" + header + "' does not match body value '" + requested.AsText + "'."));
            }
            if (requested.AsText != ProtocolVersions.Stateless)
            {
                return new HttpAnswer(400, UnsupportedVersion(id, requested.AsText));
            }
            string? methodHeader = call.Header("Mcp-Method");
            if (methodHeader != method)
            {
                string problem = methodHeader == null ? "Missing Mcp-Method header." : "Header mismatch: Mcp-Method header value '" + methodHeader + "' does not match body value '" + method + "'.";
                return new HttpAnswer(400, Error(id, JsonRpcCode.HeaderMismatch, problem));
            }
            if (method == "tools/call")
            {
                string? name = parameters.TextOrNull("name");
                if (name == null)
                {
                    return new HttpAnswer(400, Error(id, JsonRpcCode.InvalidParams, "tools/call needs params.name as a string."));
                }
                string? nameHeader = DecodeHeaderValue(call.Header("Mcp-Name"));
                if (nameHeader != name)
                {
                    string problem = nameHeader == null ? "Missing Mcp-Name header." : "Header mismatch: Mcp-Name header value '" + nameHeader + "' does not match body value '" + name + "'.";
                    return new HttpAnswer(400, Error(id, JsonRpcCode.HeaderMismatch, problem));
                }
            }
            if (!meta.Has(MetaCapabilitiesKey))
            {
                return new HttpAnswer(400, Error(id, JsonRpcCode.InvalidParams, "_meta needs \"" + MetaCapabilitiesKey + "\"."));
            }
            switch (method)
            {
                case "server/discover":
                    Json discovered = Json.Object(
                        ("supportedVersions", Json.TextList(ProtocolVersions.Supported)),
                        ("capabilities", Capabilities()),
                        ("instructions", Instructions),
                        ("ttlMs", 300000),
                        ("cacheScope", "private"));
                    return new HttpAnswer(200, Result(id, StatelessResult(discovered)));
                case "tools/list":
                    Json listed = Json.Object(("tools", ToolList()), ("ttlMs", 300000), ("cacheScope", "private"));
                    return new HttpAnswer(200, Result(id, StatelessResult(listed)));
                case "tools/call":
                    return CallTool(id, parameters, StatelessResult);
                default:
                    return new HttpAnswer(404, Error(id, JsonRpcCode.MethodNotFound, "Method not found: " + method));
            }
        }

        private HttpAnswer CallTool(Json id, Json parameters, Func<Json, Json> finish)
        {
            string? name = parameters.TextOrNull("name");
            if (name == null)
            {
                return new HttpAnswer(200, Error(id, JsonRpcCode.InvalidParams, "tools/call needs params.name as a string."));
            }
            ToolSpec? tool = Tools.Named(name);
            if (tool == null)
            {
                return new HttpAnswer(200, Error(id, JsonRpcCode.InvalidParams, "Unknown tool: " + name));
            }
            Json arguments = parameters.Get("arguments") ?? Json.Object();
            if (arguments.Kind != JsonKind.Object)
            {
                return new HttpAnswer(200, Error(id, JsonRpcCode.InvalidParams, "params.arguments must be an object."));
            }
            Refusal? badArguments = ArgumentChecker.Check(tool.Name, tool.Arguments, arguments);
            WorkItem item = queue.Post(work => RunOnMainThread(work, tool, arguments, badArguments));
            if (!item.WaitUntilTaken(takeLimit))
            {
                return new HttpAnswer(200, Result(id, finish(Busy("The game did not take the call within " + takeLimit.TotalSeconds + " seconds."))));
            }
            Json? answer = item.WaitForAnswer(AnswerLimit(tool, arguments));
            if (answer == null)
            {
                return new HttpAnswer(200, Result(id, finish(Busy("The game took the call but gave no answer in time."))));
            }
            return new HttpAnswer(200, Result(id, finish(answer)));
        }

        private void RunOnMainThread(WorkItem work, ToolSpec tool, Json arguments, Refusal? badArguments)
        {
            try
            {
                if (badArguments != null)
                {
                    work.Answer(ToolReply(ReadClockSafely(), ToolResult.Refused(badArguments)));
                    return;
                }
                game.Run(tool.Name, arguments, result => work.Answer(ToolReply(ReadClockSafely(), result)));
            }
            catch (Exception crash)
            {
                Refusal refusal = new Refusal(RefusalCode.InternalError, tool.Name + " failed inside the game: " + crash.GetType().Name + ": " + crash.Message, "Report this to the mod author. The game log has the stack trace.");
                work.Answer(ToolReply(ReadClockSafely(), ToolResult.Refused(refusal)));
                throw;
            }
        }

        private Json ReadClockSafely()
        {
            try
            {
                return Clock.Stamp(game.ReadClock());
            }
            catch (Exception)
            {
                return Json.Null;
            }
        }

        private static TimeSpan AnswerLimit(ToolSpec tool, Json arguments)
        {
            if (tool.Name == Tools.Advance)
            {
                double realSeconds = arguments.NumberOrNull("maxRealSeconds") ?? AdvanceRequest.DefaultMaxRealSeconds;
                return TimeSpan.FromSeconds(realSeconds + 20);
            }
            return TimeSpan.FromSeconds(60);
        }

        public static Json ToolReply(Json clock, ToolResult result)
        {
            Json structured = Json.Object(("ok", result.Refusal == null), ("clock", clock));
            if (result.Refusal != null)
            {
                structured.Set("error", result.Refusal.ToJson());
                if (result.Refusal.Facts != null)
                {
                    structured.Set("facts", result.Refusal.Facts);
                }
            }
            else
            {
                foreach (KeyValuePair<string, Json> field in result.Body!.Fields)
                {
                    structured.Set(field.Key, field.Value);
                }
            }
            return Json.Object(
                ("content", Json.List(Json.Object(("type", "text"), ("text", structured.ToString())))),
                ("structuredContent", structured),
                ("isError", result.Refusal != null));
        }

        private static Json Busy(string message)
        {
            Refusal refusal = new Refusal(RefusalCode.GameBusy, message, "The game may be loading. Wait a few seconds and call again.");
            return ToolReply(Json.Null, ToolResult.Refused(refusal));
        }

        private static Json ToolList() => Json.List(Tools.All.Select(tool => tool.ToListEntry()));

        private static Json Capabilities() => Json.Object(("tools", Json.Object()));

        private static Json ServerInfo()
        {
            return Json.Object(("name", ServerName), ("title", "Agent Bridge"), ("version", ServerInfoReply.ModVersion));
        }

        private static Json StatelessResult(Json result)
        {
            result.Set("resultType", "complete");
            result.Set("_meta", Json.Object((MetaServerInfoKey, ServerInfo())));
            return result;
        }

        private static Json UnsupportedVersion(Json id, string requested)
        {
            Json data = Json.Object(("supported", Json.TextList(ProtocolVersions.Supported)), ("requested", requested));
            return Error(id, JsonRpcCode.UnsupportedProtocolVersion, "Unsupported protocol version", data);
        }

        private static string? DecodeHeaderValue(string? value)
        {
            const string start = "=?base64?";
            const string end = "?=";
            if (value == null || !value.StartsWith(start, StringComparison.Ordinal) || !value.EndsWith(end, StringComparison.Ordinal))
            {
                return value;
            }
            string encoded = value.Substring(start.Length, value.Length - start.Length - end.Length);
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(encoded));
            }
            catch (FormatException)
            {
                return value;
            }
        }

        private static Json Result(Json id, Json result)
        {
            return Json.Object(("jsonrpc", "2.0"), ("id", id), ("result", result));
        }

        private static Json Error(Json id, int code, string message, Json? data = null)
        {
            Json error = Json.Object(("code", code), ("message", message));
            if (data != null)
            {
                error.Set("data", data);
            }
            return Json.Object(("jsonrpc", "2.0"), ("id", id), ("error", error));
        }
    }
}
