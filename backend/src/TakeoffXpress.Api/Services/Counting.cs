using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Helpers;
using Anthropic.Models.Messages;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

public record PlanDocument(string Name, byte[] Content);
public record CountResult(List<CountLine> Lines, string? Notes);

/// <summary>One of the three separate programs. Each sees only the plans, never another program's count.</summary>
public interface IPlanCounter
{
    string Name { get; }
    string Model { get; }
    bool IsConfigured { get; }
    Task<CountResult> CountAsync(IReadOnlyList<PlanDocument> plans, IReadOnlyList<Device> devices, CancellationToken ct);
    /// <summary>Part 2: the rough and trim lists for an approved count. The plans are not sent again. problems is what was wrong with the last try.</summary>
    Task<MaterialResult> BuildListAsync(Job job, IReadOnlyList<Device> devices, IReadOnlyList<string> problems, CancellationToken ct);
}

/// <summary>A count that failed for a reason worth telling the checker.</summary>
public class CountException(string message) : Exception(message);

/// <summary>One AI service. Both parts of the master command are one question with one answer in a fixed format.</summary>
public abstract class AiCounter(string name, string model, string? key, int limitMb) : IPlanCounter
{
    public string Name => name;
    public string Model => model;
    protected string? Key => key;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(key);

    protected abstract Task<string> AskAsync(IReadOnlyList<PlanDocument> plans, string instructions, object schema, string question, CancellationToken ct);

    public async Task<CountResult> CountAsync(IReadOnlyList<PlanDocument> plans, IReadOnlyList<Device> devices, CancellationToken ct)
    {
        if (plans.Sum(p => (long)p.Content.Length) > limitMb * 1_000_000L) throw new CountException($"The plans are over {limitMb} MB together, the most {name} takes in one count.");
        return MasterCommand.ParseCount(await AskAsync(plans, MasterCommand.CountInstructions(devices), MasterCommand.CountSchema(devices), "Count the devices and openings on these plans.", ct), devices);
    }

    public async Task<MaterialResult> BuildListAsync(Job job, IReadOnlyList<Device> devices, IReadOnlyList<string> problems, CancellationToken ct) =>
        MasterCommand.ParseList(await AskAsync([], MasterCommand.ListInstructions(job, devices, problems), MasterCommand.ListSchema(devices), "Make the rough and trim material lists for the approved count.", ct));
}

/// <remarks>The limit is 32 MB a request, and base64 adds a third.</remarks>
public class ClaudeCounter(string? key, string? model) : AiCounter("Claude", model ?? "claude-opus-5-6", key, 23)
{
    protected override async Task<string> AskAsync(IReadOnlyList<PlanDocument> plans, string instructions, object schema, string question, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = Key, Timeout = TimeSpan.FromMinutes(20) };
        var content = new List<ContentBlockParam>();
        foreach (var p in plans) content.Add(new DocumentBlockParam { Title = p.Name, Source = new Base64PdfSource { Data = Convert.ToBase64String(p.Content) } });
        content.Add(new TextBlockParam { Text = question });
        // Streamed, because a long count would otherwise outlast idle connections.
        var response = await client.Messages.CreateStreaming(new MessageCreateParams
        {
            Model = Model, MaxTokens = 64000, System = instructions,
            OutputConfig = new OutputConfig
            {
                Effort = Effort.High,
                Format = new JsonOutputFormat { Schema = JsonSerializer.SerializeToElement(schema).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone()) }
            },
            Messages = [new UserMessageParam { Content = content }]
        }, ct).Aggregate();
        if (response.StopReason != "end_turn") throw new CountException($"Claude stopped early ({response.StopReason?.Raw()}).");
        return response.Content.Select(b => b.Value).OfType<TextBlock>().Last().Text;
    }
}

/// <summary>The two services called over plain HTTP.</summary>
public abstract class HttpCounter(HttpClient http, string name, string model, string? key) : AiCounter(name, model, key, 36)
{
    /// <summary>TCP keep-alives: Azure drops connections that are silent for four minutes, and a count can think for longer.</summary>
    public static SocketsHttpHandler Handler() => new()
    {
        ConnectCallback = async (context, ct) =>
        {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 60);
                socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 30);
                await socket.ConnectAsync(context.DnsEndPoint, ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };

    protected async Task<JsonDocument> PostAsync(string url, object body, Action<HttpRequestMessage> authorize, string service, CancellationToken ct)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(body);
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(json) };
            request.Content.Headers.ContentType = new("application/json");
            authorize(request);
            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode) return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var status = (int)response.StatusCode;
            if (attempt < 3 && (status == 429 || status >= 500))
            {
                await Task.Delay(TimeSpan.FromSeconds(10 * attempt), ct);
                continue;
            }
            throw new CountException($"{service} answered with error {status}{Reason(await response.Content.ReadAsStringAsync(ct))}.");
        }
    }

    private static string Reason(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.GetProperty("error").GetProperty("message").GetString() is { Length: > 0 } m ? ": " + m[..Math.Min(300, m.Length)].TrimEnd('.') : "";
        }
        catch { return ""; }
    }
}

public class OpenAiCounter(HttpClient http, string? key, string? model) : HttpCounter(http, "OpenAI", model ?? "gpt-6.3-astra", key)
{    protected override async Task<string> AskAsync(IReadOnlyList<PlanDocument> plans, string instructions, object schema, string question, CancellationToken ct)
    {
        var content = plans.Select(object (p) => new { type = "input_file", filename = p.Name, file_data = "data:application/pdf;base64," + Convert.ToBase64String(p.Content), detail = "high" })
            .Append(new { type = "input_text", text = question }).ToArray();
        using var doc = await PostAsync("https://api.openai.com/v1/responses", new
        {
            model = Model, store = false, max_output_tokens = 64000, reasoning = new { effort = "high" }, instructions,
            input = new[] { new { role = "user", content } },
            text = new { format = new { type = "json_schema", name = "takeoff", strict = true, schema } }
        }, r => r.Headers.Authorization = new("Bearer", Key), Name, ct);
        return ReadText(doc.RootElement);
    }

    public static string ReadText(JsonElement root)
    {
        if (root.GetProperty("status").GetString() is var status and not "completed") throw new CountException($"OpenAI stopped early ({status}).");
        var parts = root.GetProperty("output").EnumerateArray().Where(o => o.GetProperty("type").GetString() == "message").SelectMany(o => o.GetProperty("content").EnumerateArray()).ToList();
        if (parts.Any(p => p.GetProperty("type").GetString() == "refusal")) throw new CountException("OpenAI declined to count these plans.");
        return string.Concat(parts.Where(p => p.GetProperty("type").GetString() == "output_text").Select(p => p.GetProperty("text").GetString()));
    }
}

public class GeminiCounter(HttpClient http, string? key, string? model) : HttpCounter(http, "Gemini", model ?? "gemini-4-carbon", key)
{    protected override async Task<string> AskAsync(IReadOnlyList<PlanDocument> plans, string instructions, object schema, string question, CancellationToken ct)
    {
        var input = plans.Select(object (p) => new { type = "document", data = Convert.ToBase64String(p.Content), mime_type = "application/pdf", resolution = "high" })
            .Append(new { type = "text", text = question }).ToArray();
        using var doc = await PostAsync("https://generativelanguage.googleapis.com/v1beta/interactions", new
        {
            model = Model, store = false, system_instruction = instructions, input,
            generation_config = new { thinking_level = "high", max_output_tokens = 64000 },
            response_format = new { type = "text", mime_type = "application/json", schema }
        }, r => { r.Headers.Add("x-goog-api-key", Key); r.Headers.Add("Api-Revision", "2026-05-20"); }, Name, ct);
        return ReadText(doc.RootElement);
    }

    public static string ReadText(JsonElement root)
    {
        if (root.GetProperty("status").GetString() is var status and not "completed") throw new CountException($"Gemini stopped early ({status}).");
        var last = root.GetProperty("steps").EnumerateArray().LastOrDefault(s => s.GetProperty("type").GetString() == "model_output");
        if (last.ValueKind != JsonValueKind.Object) throw new CountException("Gemini gave no answer.");
        return string.Concat(last.GetProperty("content").EnumerateArray().Where(c => c.GetProperty("type").GetString() == "text").Select(c => c.GetProperty("text").GetString()));
    }
}

/// <summary>Development only, when no real program has a key: made-up counts that disagree in places, so the screens can be tried. It never reads the plans.</summary>
public class DemoCounter(int number) : IPlanCounter
{
    public string Name => $"Demo {number}";
    public string Model => "made-up numbers";
    public bool IsConfigured => true;

    public Task<CountResult> CountAsync(IReadOnlyList<PlanDocument> plans, IReadOnlyList<Device> devices, CancellationToken ct)
    {
        static CountLine L(string room, int gang, int openings, string? unsure, params (string, int)[] contents)
        {
            var line = new CountLine { Room = room, Gang = gang, Quantity = openings, Unsure = unsure is not null, Note = unsure, Sheet = "E1" };
            Opening.Fill(line, contents);
            return line;
        }
        List<CountLine> lines =
        [
            L("Kitchen", 1, 2, null, ("receptacle", 1)), L("Kitchen", 1, number == 2 ? 3 : 4, null, ("receptacle_gfci", 1)), L("Kitchen", 0, 6, null, ("light_recessed", 1)), L("Kitchen", 4, 1, null, ("switch_1p", 2), ("receptacle", 2)),
            L("Living Room", 1, 5 + number, null, ("receptacle", 1)), L("Living Room", 0, 1, null, ("fan_ceiling", 1)), L("Living Room", 4, 1, null, ("switch_1p", 4)),
            L(number == 1 ? "BEDROOM #1" : "Bedroom 1", 1, 5, null, ("receptacle", 1)), L("Bedroom 1", 0, 1, null, ("smoke_co", 1)), L("Bedroom 1", number == 3 ? 1 : 2, 1, null, number == 3 ? [("switch_1p", 1)] : [("switch_1p", 1), ("dimmer", 1)]),
            L("Bath", 1, 1, null, ("receptacle_gfci", 1)), L("Bath", 0, 1, null, ("fan_exhaust", 1)), L("Bath", 0, 1, number == 3 ? "low 1, high 2, symbol partly covered by a dimension" : null, ("light_wall", 1)),
            L("Exterior", 1, 2, null, ("receptacle_wp", 1)), L("Exterior", 0, 3, null, ("light_exterior", 1)), L("Garage", 0, 1, null, ("panel", 1))
        ];
        return Task.FromResult(new CountResult(lines, "Demo: these numbers are made up. The plans were not read."));
    }

    public Task<MaterialResult> BuildListAsync(Job job, IReadOnlyList<Device> devices, IReadOnlyList<string> problems, CancellationToken ct) => Task.FromResult(PlainLists(job, devices));

    /// <summary>One box, one plate and the devices for each opening, with nothing looked up or estimated. For demos and tests.</summary>
    public static MaterialResult PlainLists(Job job, IReadOnlyList<Device> devices)
    {
        var names = devices.ToDictionary(d => d.Code);
        var lines = new List<MaterialLine>();
        void Add(MaterialList list, string category, string description, int quantity, string code = "", int gang = 0) =>
            lines.Add(new MaterialLine { List = list, Sort = lines.Count, Category = category, Description = description, Calculated = quantity, DeviceCode = code, Gang = gang, Verify = category is "panel" or "fixture_box" });
        foreach (var (gang, boxes) in ApprovedCount.Boxes(job)) Add(MaterialList.Rough, "box", $"{gang}-gang box", boxes, gang: gang);
        foreach (var d in ApprovedCount.Devices(job))
            if (d.Code == "panel") Add(MaterialList.Rough, "panel", "Panelboard", d.Total, d.Code);
            else if (!(ListCheck.OwnerSuppliesFixtures(job) && (d.Code.StartsWith("light_") || d.Code == "fan_ceiling"))) Add(MaterialList.Trim, "device", Opening.Name(d.Code, d.Description, names), d.Total, d.Code);
        foreach (var (gang, boxes) in ApprovedCount.Boxes(job)) Add(MaterialList.Trim, "plate", $"{gang}-gang plate", boxes, gang: gang);
        return new MaterialResult(lines, "Demo: made without an AI program.\nWire: contractor to provide quantities.");
    }
}
