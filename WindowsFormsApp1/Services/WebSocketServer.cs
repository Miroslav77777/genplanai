using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.Reflection;

namespace YourCADabilityApp.Services
{
    // Minimal WebSocket server implemented over TcpListener to avoid HttpListener conflicts.
    public class WebSocketServer
    {
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private Task _acceptTask;
        private readonly CommandService _commandService;
        private readonly string _prefix; // http://localhost:3000 or similar
        private readonly int _port;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        private volatile bool _running = false;

        public WebSocketServer(CommandService commandService)
        {
            _commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));
            var env = Environment.GetEnvironmentVariable("WS_BIND_ADDRESS") ?? "http://localhost:8081";
            _prefix = env;
            // try to parse port
            int p = 8080;
            try
            {
                var uri = new Uri(env);
                p = uri.Port;
            }
            catch { }
            _port = p;
        }

        public void Start()
        {
            if (_acceptTask != null) return;
            _cts = new CancellationTokenSource();

            try
            {
                _listener = new TcpListener(System.Net.IPAddress.Loopback, _port);
                _listener.Start();
                _running = true;
                _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token));
                _commandService?.OnLog?.Invoke($"WebSocket server listening on ws://localhost:{_port}/");
            }
            catch (Exception ex)
            {
                _running = false;
                _commandService?.OnLog?.Invoke($"Failed to bind WebSocket server on port {_port}: {ex.Message}");
                throw;
            }
        }

        public void Stop()
        {
            try
            {
                _cts?.Cancel();
                _running = false;
                try { _listener?.Stop(); } catch { }
                lock (_clients)
                {
                    foreach (var c in _clients.ToArray())
                    {
                        try { c.Close(); } catch { }
                    }
                    _clients.Clear();
                }
            }
            catch { }
        }

        public bool IsRunning => _running;

        private async Task AcceptLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _running)
            {
                TcpClient client = null;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception)
                {
                    await Task.Delay(100).ConfigureAwait(false);
                    continue;
                }

                _ = Task.Run(() => HandleClientAsync(client, ct));
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
        {
            NetworkStream ns = null;
            try
            {
                ns = client.GetStream();
                // read HTTP handshake
                var header = await ReadHttpHeaderAsync(ns, ct).ConfigureAwait(false);
                if (string.IsNullOrEmpty(header)) { client.Close(); return; }
                // parse sec-websocket-key
                var key = GetHeaderValue(header, "Sec-WebSocket-Key");
                if (string.IsNullOrEmpty(key))
                {
                    // respond 400
                    var resp = "HTTP/1.1 400 Bad Request\r\nContent-Length:0\r\n\r\n";
                    var b = Encoding.ASCII.GetBytes(resp);
                    await ns.WriteAsync(b, 0, b.Length, ct).ConfigureAwait(false);
                    client.Close();
                    return;
                }

                var accept = ComputeWebSocketAccept(key);
                var response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
                var respBytes = Encoding.ASCII.GetBytes(response);
                await ns.WriteAsync(respBytes, 0, respBytes.Length, ct).ConfigureAwait(false);

                lock (_clients) { _clients.Add(client); }

                // initial status message
                await SendJsonToClientAsync(client, new Dictionary<string, object> { ["role"] = "assistant", ["content"] = "connected", ["status"] = "connected", ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }).ConfigureAwait(false);

                // read frames
                while (!ct.IsCancellationRequested && client.Connected)
                {
                    var msg = await ReadMessageAsync(ns, ct).ConfigureAwait(false);
                    if (msg == null) break;
                    if (msg.Length == 0) continue;

                    // handle message
                    try
                    {
                        var s = msg;
                        if (s.Contains("\"type\":\"user_message\""))
                        {
                            var idx = s.IndexOf("\"message\":");
                            string text = null;
                            if (idx >= 0)
                            {
                                var sub = s.Substring(idx + 10);
                                var firstQuote = sub.IndexOf('"');
                                if (firstQuote >= 0)
                                {
                                    var rest = sub.Substring(firstQuote + 1);
                                    var endQuote = rest.IndexOf('"');
                                    if (endQuote >= 0) text = rest.Substring(0, endQuote);
                                }
                            }
                            if (string.IsNullOrWhiteSpace(text)) text = s;

                            await SendJsonToClientAsync(client, new Dictionary<string, object> { ["role"] = "assistant", ["content"] = "Экспорт сцены", ["status"] = "exporting_scene", ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }).ConfigureAwait(false);
                            var result = await _commandService.SendPromptAndExecuteAsync(text).ConfigureAwait(false);
                            var respObj = new Dictionary<string, object>
                            {
                                ["role"] = "assistant",
                                ["content"] = "Команды выполнены",
                                ["content"] = result.Content,
                                ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                                ["responseType"] = result.ResponseType,
                                ["commands"] = result.Commands
                            };
                            await SendJsonToClientAsync(client, respObj).ConfigureAwait(false);
                        }
                        else
                        {
                            await SendStringToClientAsync(client, "Принято: " + s).ConfigureAwait(false);
                        }
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            finally
            {
                try { if (ns != null) ns.Close(); } catch { }
                try { client.Close(); } catch { }
                lock (_clients) { _clients.Remove(client); }
            }
        }

        private static string GetHeaderValue(string headers, string name)
        {
            var lines = headers.Split(new[] { "\r\n" }, StringSplitOptions.None);
            foreach (var line in lines)
            {
                var idx = line.IndexOf(':');
                if (idx <= 0) continue;
                var key = line.Substring(0, idx).Trim();
                if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                {
                    return line.Substring(idx + 1).Trim();
                }
            }
            return null;
        }

        private static async Task<string> ReadHttpHeaderAsync(NetworkStream ns, CancellationToken ct)
        {
            var sb = new StringBuilder();
            var buffer = new byte[1];
            int state = 0; // detect \r\n\r\n

            while (!ct.IsCancellationRequested)
            {
                int read = 0;
                try { read = await ns.ReadAsync(buffer, 0, 1, ct).ConfigureAwait(false); } catch { break; }
                if (read == 0) break;
                sb.Append((char)buffer[0]);
                // update state
                if (buffer[0] == '\r' && state % 2 == 0) { state++; }
                else if (buffer[0] == '\n' && state % 2 == 1) { state++; }
                else state = 0;
                if (state == 4) break;
            }
            return sb.ToString();
        }

        private static string ComputeWebSocketAccept(string key)
        {
            var guid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
            var sha1 = SHA1.Create();
            var src = Encoding.ASCII.GetBytes(key + guid);
            var hash = sha1.ComputeHash(src);
            return Convert.ToBase64String(hash);
        }

        private static async Task<string> ReadMessageAsync(NetworkStream ns, CancellationToken ct)
        {
            var header = new byte[2];
            int r = await ReadExactAsync(ns, header, 0, 2, ct).ConfigureAwait(false);
            if (r == 0) return null;
            byte b0 = header[0];
            byte b1 = header[1];
            bool fin = (b0 & 0x80) != 0;
            int opcode = b0 & 0x0F;
            bool masked = (b1 & 0x80) != 0;
            ulong len = (ulong)(b1 & 0x7F);
            if (len == 126)
            {
                var ext = new byte[2];
                await ReadExactAsync(ns, ext, 0, 2, ct).ConfigureAwait(false);
                if (BitConverter.IsLittleEndian) Array.Reverse(ext);
                len = BitConverter.ToUInt16(ext, 0);
            }
            else if (len == 127)
            {
                var ext = new byte[8];
                await ReadExactAsync(ns, ext, 0, 8, ct).ConfigureAwait(false);
                if (BitConverter.IsLittleEndian) Array.Reverse(ext);
                len = BitConverter.ToUInt64(ext, 0);
            }
            byte[] mask = null;
            if (masked)
            {
                mask = new byte[4];
                await ReadExactAsync(ns, mask, 0, 4, ct).ConfigureAwait(false);
            }
            if (len > int.MaxValue) return null;
            var payload = new byte[(int)len];
            if (len > 0) await ReadExactAsync(ns, payload, 0, (int)len, ct).ConfigureAwait(false);
            if (masked && mask != null)
            {
                for (int i = 0; i < payload.Length; i++) payload[i] = (byte)(payload[i] ^ mask[i % 4]);
            }
            if (opcode == 8) // close
            {
                return null;
            }
            if (opcode == 1) // text
            {
                return Encoding.UTF8.GetString(payload);
            }
            return null;
        }

        private static async Task<int> ReadExactAsync(NetworkStream ns, byte[] buffer, int offset, int count, CancellationToken ct)
        {
            int read = 0;
            while (read < count)
            {
                int r = 0;
                try { r = await ns.ReadAsync(buffer, offset + read, count - read, ct).ConfigureAwait(false); } catch { return 0; }
                if (r == 0) return 0;
                read += r;
            }
            return read;
        }

        private Task SendStringToClientAsync(TcpClient client, string text)
        {
            return SendBytesToClientAsync(client, Encoding.UTF8.GetBytes(text), 1);
        }

        private Task SendJsonToClientAsync(TcpClient client, object obj)
        {
            string json = obj is string s ? s : SimpleJson(obj);
            return SendStringToClientAsync(client, json);
        }

        private async Task SendBytesToClientAsync(TcpClient client, byte[] payload, int opcode)
        {
            try
            {
                var ns = client.GetStream();
                List<byte> frame = new List<byte>();
                byte b0 = (byte)(0x80 | (opcode & 0x0F));
                frame.Add(b0);
                if (payload.Length <= 125)
                {
                    frame.Add((byte)payload.Length);
                }
                else if (payload.Length <= ushort.MaxValue)
                {
                    frame.Add(126);
                    var ext = BitConverter.GetBytes((ushort)payload.Length);
                    if (BitConverter.IsLittleEndian) Array.Reverse(ext);
                    frame.AddRange(ext);
                }
                else
                {
                    frame.Add(127);
                    var ext = BitConverter.GetBytes((ulong)payload.Length);
                    if (BitConverter.IsLittleEndian) Array.Reverse(ext);
                    frame.AddRange(ext);
                }
                frame.AddRange(payload);
                var buf = frame.ToArray();
                await ns.WriteAsync(buf, 0, buf.Length).ConfigureAwait(false);
            }
            catch { }
        }

        private static string SimpleJson(object obj)
        {
            try
            {
                return SerializeJsonValue(obj);
            }
            catch { return obj?.ToString() ?? ""; }
        }

        private static string SerializeJsonValue(object value)
        {
            if (value == null) return "null";
            if (value is string str) return "\"" + EscapeJson(str) + "\"";
            if (value is bool b) return b ? "true" : "false";
            if (value is byte || value is sbyte || value is short || value is ushort ||
                value is int || value is uint || value is long || value is ulong ||
                value is float || value is double || value is decimal)
            {
                return Convert.ToString(value, CultureInfo.InvariantCulture);
            }

            if (value is IDictionary<string, object> dict)
            {
                var sb = new StringBuilder();
                sb.Append('{');
                var first = true;
                foreach (var kv in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('"').Append(EscapeJson(kv.Key)).Append('"').Append(':');
                    sb.Append(SerializeJsonValue(kv.Value));
                }
                sb.Append('}');
                return sb.ToString();
            }

            if (value is IEnumerable enumerable && !(value is string))
            {
                var sb = new StringBuilder();
                sb.Append('[');
                var first = true;
                foreach (var item in enumerable)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append(SerializeJsonValue(item));
                }
                sb.Append(']');
                return sb.ToString();
            }

            return SerializePublicProperties(value);
        }

        private static string SerializePublicProperties(object value)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            var first = true;
            foreach (var prop in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!prop.CanRead) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(EscapeJson(ToCamelCase(prop.Name))).Append('"').Append(':');
                sb.Append(SerializeJsonValue(prop.GetValue(value, null)));
            }
            sb.Append('}');
            return sb.ToString();
        }

        private static string ToCamelCase(string value)
        {
            if (string.IsNullOrEmpty(value) || char.IsLower(value[0])) return value;
            return char.ToLowerInvariant(value[0]) + value.Substring(1);
        }

        private static string EscapeJson(string value)
        {
            if (value == null) return "";
            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t");
        }
    }
}
