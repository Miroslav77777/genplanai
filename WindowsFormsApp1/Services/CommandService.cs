using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CADability;
using CADability.GeoObject;
using YourPluginNamespace;

namespace YourCADabilityApp.Services
{
    // DTOs
    class SceneObjectDto
    {
        public string Handle { get; set; }
        public string Number { get; set; }
        public string Shape { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
    }

    class SceneDto
    {
        public List<SceneObjectDto> Objects { get; set; }
    }

    class PlanRequest
    {
        public string Prompt { get; set; }
        public SceneDto Scene { get; set; }
    }

    public class BackendCommand
    {
        public string Action { get; set; }
        public string Handle { get; set; }
        public string TargetHandle { get; set; }
        public double Dx { get; set; }
        public double Dy { get; set; }
        public double AngleDeg { get; set; }
    }

    class PlanResponse
    {
        public List<BackendCommand> Commands { get; set; }
    }

    public class CommandExecutionResult
    {
        public string ResponseType { get; set; } = "execute";
        public string Message { get; set; } = "";
        public string ClarifyingQuestion { get; set; }
        public List<string> Recommendations { get; set; } = new List<string>();
        public List<BackendCommand> Commands { get; set; } = new List<BackendCommand>();

        public string Content
        {
            get
            {
                var text = !string.IsNullOrWhiteSpace(ClarifyingQuestion) ? ClarifyingQuestion : Message;
                if (string.IsNullOrWhiteSpace(text))
                {
                    text = Commands != null && Commands.Count > 0
                        ? "Команды выполнены."
                        : "Я не понял запрос.";
                }

                if (Recommendations != null && Recommendations.Count > 0)
                {
                    var sb = new StringBuilder(text.Trim());
                    sb.AppendLine();
                    sb.AppendLine();
                    sb.AppendLine("Рекомендации по промпту:");
                    foreach (var item in Recommendations)
                    {
                        if (!string.IsNullOrWhiteSpace(item)) sb.AppendLine("- " + item.Trim());
                    }
                    return sb.ToString().TrimEnd();
                }

                return text;
            }
        }

        public static CommandExecutionResult Reject(string message, IEnumerable<string> recommendations = null)
        {
            return new CommandExecutionResult
            {
                ResponseType = "reject",
                Message = message,
                Recommendations = recommendations == null ? DefaultRecommendations() : recommendations.ToList(),
                Commands = new List<BackendCommand>()
            };
        }

        private static List<string> DefaultRecommendations()
        {
            return new List<string>
            {
                "Укажите действие: переместить, повернуть, удалить, поменять местами или сбросить выбор.",
                "Укажите номер объекта так, как он подписан на чертеже.",
                "Для перемещения добавьте направление и расстояние, например: 'перемести объект 3 вправо на 150'."
            };
        }
    }

    // Service that centralizes commands for manipulating objects and communication with AI backend
    public class CommandService
    {
        private readonly ObjectManager _objectManager;
        private readonly GeometryService _geometryService;
        private readonly ValidationService _validationService;
        private readonly HttpClient _http = new HttpClient();
        private readonly string _backendUrl;

        // Callbacks to integrate with UI
        public Action<string> OnLog { get; set; }
        public Action RequestRefresh { get; set; }
        public Func<IReadOnlyList<CadLinkedObject>> GetObjects { get; set; }

        public CommandService(ObjectManager objectManager, GeometryService geometryService, ValidationService validationService)
        {
            _objectManager = objectManager ?? throw new ArgumentNullException(nameof(objectManager));
            _geometryService = geometryService ?? throw new ArgumentNullException(nameof(geometryService));
            _validationService = validationService ?? throw new ArgumentNullException(nameof(validationService));
            // read backend url from env
            _backendUrl = Environment.GetEnvironmentVariable("BACKEND_URL") ?? "http://172.20.10.5:8000";
        }

        private void Log(string msg)
        {
            try { OnLog?.Invoke(msg); } catch { }
        }

        public string ExportSceneJson()
        {
            var objects = GetObjects?.Invoke();
            var list = new List<SceneObjectDto>();
            if (objects != null)
            {
                foreach (var o in objects)
                {
                    if (o == null) continue;
                    if (!o.HasLabel) continue;
                    if (!o.ContainsTextPoint()) continue; // only figures with text inside
                    var c = o.GetCenter();
                    list.Add(new SceneObjectDto
                    {
                        Handle = o.Id,
                        Number = o.Label?.Text ?? "",
                        Shape = "polyline",
                        X = c.x,
                        Y = c.y
                    });
                }
            }

            var scene = new SceneDto { Objects = list };
            var req = new PlanRequest { Prompt = string.Empty, Scene = scene };
            return BuildJson(req);
        }

        public async Task<CommandExecutionResult> SendPromptAndExecuteAsync(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt))
            {
                return CommandExecutionResult.Reject("Я не понял запрос: сообщение пустое.");
            }

            // prepare request
            var objects = GetObjects?.Invoke();
            var scene = new SceneDto { Objects = new List<SceneObjectDto>() };
            if (objects != null)
            {
                foreach (var o in objects)
                {
                    if (o == null) continue;
                    if (!o.HasLabel) continue;
                    if (!o.ContainsTextPoint()) continue;
                    var c = o.GetCenter();
                    scene.Objects.Add(new SceneObjectDto
                    {
                        Handle = o.Id,
                        Number = o.Label?.Text ?? "",
                        Shape = "polyline",
                        X = c.x,
                        Y = c.y
                    });
                }
            }

            var planReq = new PlanRequest { Prompt = prompt, Scene = scene };
            string body = BuildJson(planReq);

            Log("exporting_scene");

            var url = _backendUrl.TrimEnd('/') + "/plan";

            HttpContent content = new StringContent(body, Encoding.UTF8, "application/json");
            try
            {
                Log("sending_to_ai");
                var resp = await _http.PostAsync(url, content).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                {
                    var txt = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    Log($"error: backend returned {(int)resp.StatusCode} {txt}");
                    var detail = ExtractJsonString(txt, "detail");
                    return CommandExecutionResult.Reject(
                        "Не удалось обработать запрос через AI-бэкенд." + (string.IsNullOrWhiteSpace(detail) ? "" : " " + detail),
                        new[]
                        {
                            "Проверьте, что OllamaFormatter запущен и доступен.",
                            "Попробуйте сформулировать команду короче: действие, номер объекта, параметры.",
                            "Например: 'перемести объект 3 вправо на 150'."
                        });
                }

                Log("thinking");
                var respText = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                var result = ParseBackendResponse(respText);

                // execute commands only after the backend confirms that the prompt is actionable
                if (string.Equals(result.ResponseType, "execute", StringComparison.OrdinalIgnoreCase) && result.Commands != null)
                {
                foreach (var c in result.Commands)
                {
                    try
                    {
                        await ExecuteCommandAsync(c).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        Log($"error executing command: {ex.Message}");
                    }
                }

                    RequestRefresh?.Invoke();
                Log("Команды выполнены");
                }
                else
                {
                    Log(string.IsNullOrWhiteSpace(result.Content) ? "AI запросил уточнение" : result.Content);
                }

                return result;
            }
            catch (Exception ex)
            {
                Log($"error: {ex.Message}");
                return CommandExecutionResult.Reject(
                    $"Я не смог обработать запрос из-за ошибки связи с AI-бэкендом.\n\nТехнические детали:\n{ex.Message}",
                    new[]
                    {
                        "Проверьте, что Ollama и OllamaFormatter запущены.",
                        "Повторите команду в формате: действие + номер объекта + параметры.",
                        "Например: 'поверни объект 2 на 30 градусов'."
                    });
            }
        }

        private Task ExecuteCommandAsync(BackendCommand cmd)
        {
            if (cmd == null || string.IsNullOrEmpty(cmd.Action)) return Task.CompletedTask;
            var objs = GetObjects?.Invoke();

            switch (cmd.Action.ToLowerInvariant())
            {
                case "move":
                    if (string.IsNullOrEmpty(cmd.Handle)) break;
                    var o = objs?.FirstOrDefault(x => x.Id == cmd.Handle);
                    if (o != null)
                    {
                        _objectManager.MoveObject(o, new GeoVector(cmd.Dx, cmd.Dy, 0));
                        if (!_validationService.ValidateAll(objs).ShouldContinue())
                        {
                            _objectManager.Undo();
                            Log($"✗ Отмена перемещения объекта {o.DisplayName} ({cmd.Handle}): не пройдена валидация");
                        }
                        else
                        {
                            Log($"✓ Перемещён объект {o.DisplayName} ({cmd.Handle}) на ({cmd.Dx},{cmd.Dy})");
                        }
                    }
                    break;
                case "rotate":
                    if (string.IsNullOrEmpty(cmd.Handle)) break;
                    var o2 = objs?.FirstOrDefault(x => x.Id == cmd.Handle);
                    if (o2 != null)
                    {
                        var center = _geometryService.GetObjectCenter(o2);
                        _objectManager.RotateObject(o2, cmd.AngleDeg * Math.PI / 180.0, center);
                        if (!_validationService.ValidateAll(objs).ShouldContinue())
                        {
                            _objectManager.Undo();
                            Log($"✗ Отмена поворота объекта {o2.DisplayName}: не пройдена валидация");
                        }
                        else
                        {
                            Log($"✓ Повернут объект {o2.DisplayName} ({cmd.Handle}) на {cmd.AngleDeg}°");
                        }
                    }
                    break;
                case "delete":
                    if (string.IsNullOrEmpty(cmd.Handle)) break;
                    var od = objs?.FirstOrDefault(x => x.Id == cmd.Handle);
                    if (od != null)
                    {
                        _objectManager.RemoveObject(od);
                        Log($"✓ Удалён объект ({cmd.Handle})");
                    }
                    break;
                case "swap":
                    if (string.IsNullOrEmpty(cmd.Handle) || string.IsNullOrEmpty(cmd.TargetHandle)) break;
                    var a = objs?.FirstOrDefault(x => x.Id == cmd.Handle);
                    var b = objs?.FirstOrDefault(x => x.Id == cmd.TargetHandle);
                    if (a != null && b != null)
                    {
                        _objectManager.SwapObjects(a, b);
                        if (!_validationService.ValidateAll(objs).ShouldContinue())
                        {
                            _objectManager.Undo();
                            Log($"✗ Отмена обмена: не пройдена валидация");
                        }
                        else
                        {
                            Log($"✓ Поменяны местами {cmd.Handle} и {cmd.TargetHandle}");
                        }
                    }
                    break;
                case "clear_selection":
                    // simply request UI to clear selection
                    RequestRefresh?.Invoke();
                    Log("Выбор сброшен");
                    break;
                default:
                    Log($"unknown action: {cmd.Action}");
                    break;
            }

            return Task.CompletedTask;
        }

        // Very small JSON builder for our simple request objects.
        private string EscapeString(string s)
        {
            if (s == null) return "";
            return s
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n")
                .Replace("\t", "\\t");
        }

        private string BuildJson(PlanRequest req)
        {
            var sb = new StringBuilder();
            sb.Append('{');
            sb.Append("\"prompt\":\"").Append(EscapeString(req.Prompt ?? "")).Append('\"');
            sb.Append(",\"scene\":{");
            sb.Append("\"objects\":[");
            if (req.Scene?.Objects != null)
            {
                bool first = true;
                foreach (var o in req.Scene.Objects)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    sb.Append('{');
                    sb.Append("\"handle\":\"").Append(EscapeString(o.Handle ?? "")).Append('\"');
                    sb.Append(',');
                    sb.Append("\"number\":\"").Append(EscapeString(o.Number ?? "")).Append('\"');
                    sb.Append(',');
                    sb.Append("\"shape\":\"").Append(EscapeString(o.Shape ?? "")).Append('\"');
                    sb.Append(',');
                    sb.Append("\"x\":").Append(o.X.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    sb.Append(',');
                    sb.Append("\"y\":").Append(o.Y.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    sb.Append('}');
                }
            }
            sb.Append(']');
            sb.Append('}');
            sb.Append('}');
            return sb.ToString();
        }

        // Simple parser for backend response JSON that expects {"commands":[{...}, ...]}
        private CommandExecutionResult ParseBackendResponse(string json)
        {
            var result = new CommandExecutionResult();
            if (string.IsNullOrWhiteSpace(json)) return result;
            try
            {
                result.ResponseType = ExtractJsonString(json, "response_type") ?? "execute";
                result.Message = ExtractJsonString(json, "message") ?? "";
                result.ClarifyingQuestion = ExtractJsonString(json, "clarifying_question");
                result.Recommendations = ExtractJsonStringArray(json, "recommendations");

                int idx = json.IndexOf("\"commands\"");
                if (idx < 0) return result;
                int arrStart = json.IndexOf('[', idx);
                if (arrStart < 0) return result;
                int depth = 1;
                int i = arrStart + 1;
                int arrEnd = -1;
                for (; i < json.Length; i++)
                {
                    if (json[i] == '[') depth++;
                    else if (json[i] == ']') { depth--; if (depth == 0) { arrEnd = i; break; } }
                }
                if (arrEnd < 0) return result;
                var inner = json.Substring(arrStart + 1, arrEnd - arrStart - 1);

                int pos = 0;
                while (pos < inner.Length)
                {
                    int start = inner.IndexOf('{', pos);
                    if (start < 0) break;
                    int d = 1;
                    int j = start + 1;
                    for (; j < inner.Length; j++)
                    {
                        if (inner[j] == '{') d++;
                        else if (inner[j] == '}') { d--; if (d == 0) break; }
                    }
                    if (j >= inner.Length) break;
                    var part = inner.Substring(start, j - start + 1);
                    var cmd = new BackendCommand();
                    var actionM = Regex.Match(part, "\\\"action\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"");
                    if (actionM.Success) cmd.Action = actionM.Groups[1].Value;
                    var handleM = Regex.Match(part, "\\\"handle\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"");
                    if (handleM.Success) cmd.Handle = handleM.Groups[1].Value;
                    var targetM = Regex.Match(part, "\\\"target_handle\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"");
                    if (targetM.Success) cmd.TargetHandle = targetM.Groups[1].Value;
                    var dxM = Regex.Match(part, "\\\"dx\\\"\\s*:\\s*([-0-9.+eE]+)");
                    if (dxM.Success && double.TryParse(dxM.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dx)) cmd.Dx = dx;
                    var dyM = Regex.Match(part, "\\\"dy\\\"\\s*:\\s*([-0-9.+eE]+)");
                    if (dyM.Success && double.TryParse(dyM.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double dy)) cmd.Dy = dy;
                    var angM = Regex.Match(part, "\\\"angle_deg\\\"\\s*:\\s*([-0-9.+eE]+)");
                    if (angM.Success && double.TryParse(angM.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ang)) cmd.AngleDeg = ang;
                    if (!string.IsNullOrEmpty(cmd.Action)) result.Commands.Add(cmd);
                    pos = j + 1;
                }
            }
            catch { }
            return result;
        }

        private static string ExtractJsonString(string json, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(propertyName)) return null;

            var pattern = "\\\"" + Regex.Escape(propertyName) + "\\\"\\s*:\\s*(null|\\\"((?:\\\\.|[^\\\"\\\\])*)\\\")";
            var match = Regex.Match(json, pattern);
            if (!match.Success || string.Equals(match.Groups[1].Value, "null", StringComparison.OrdinalIgnoreCase)) return null;
            return UnescapeJsonString(match.Groups[2].Value);
        }

        private static List<string> ExtractJsonStringArray(string json, string propertyName)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(propertyName)) return result;

            var idx = json.IndexOf("\"" + propertyName + "\"", StringComparison.Ordinal);
            if (idx < 0) return result;
            var arrStart = json.IndexOf('[', idx);
            if (arrStart < 0) return result;

            var depth = 1;
            var arrEnd = -1;
            var inString = false;
            var escape = false;
            for (var i = arrStart + 1; i < json.Length; i++)
            {
                var ch = json[i];
                if (escape)
                {
                    escape = false;
                    continue;
                }
                if (ch == '\\' && inString)
                {
                    escape = true;
                    continue;
                }
                if (ch == '"')
                {
                    inString = !inString;
                    continue;
                }
                if (inString) continue;
                if (ch == '[') depth++;
                else if (ch == ']')
                {
                    depth--;
                    if (depth == 0)
                    {
                        arrEnd = i;
                        break;
                    }
                }
            }

            if (arrEnd < 0) return result;
            var inner = json.Substring(arrStart + 1, arrEnd - arrStart - 1);
            foreach (Match match in Regex.Matches(inner, "\\\"((?:\\\\.|[^\\\"\\\\])*)\\\""))
            {
                var text = UnescapeJsonString(match.Groups[1].Value);
                if (!string.IsNullOrWhiteSpace(text)) result.Add(text);
            }

            return result;
        }

        private static string UnescapeJsonString(string value)
        {
            if (value == null) return null;
            return Regex.Unescape(value);
        }
    }
}
