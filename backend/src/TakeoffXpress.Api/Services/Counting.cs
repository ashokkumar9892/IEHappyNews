using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Helpers;
using Anthropic.Models.Messages;
using TakeoffXpress.Api.Data;

namespace TakeoffXpress.Api.Services;

/// <summary>One of the three separate programs. Each sees only the plans, never another program's count.</summary>
public interface IPlanCounter
{
    string Name { get; }
    string Model { get; }
    bool IsConfigured { get; }
    /// <summary>Part 1 of the master command.</summary>
    Task<CountResult> CountAsync(Job job, PlanSet plans, CancellationToken ct);
    /// <summary>Part 2: the two orders for an approved count. problems is what was wrong with the last try.</summary>
    Task<MaterialResult> BuildListAsync(Job job, PlanSet plans, IReadOnlyList<string> problems, CancellationToken ct);
}

/// <summary>A count that failed for a reason worth telling the checker.</summary>
public class CountException(string message) : Exception(message);

/// <summary>One AI service. Both parts are the whole master command with its blanks filled in, the sheet and its sections, and one answer in a fixed format.</summary>
public abstract class AiCounter(string name, string model, string? key) : IPlanCounter
{
    public string Name => name;
    public string Model => model;
    protected string? Key => key;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(key);

    protected abstract Task<string> AskAsync(IReadOnlyList<PlanImage> images, string instructions, object schema, string question, CancellationToken ct);

    public Task<CountResult> CountAsync(Job job, PlanSet plans, CancellationToken ct) => CountCheck.UntilItAddsUpAsync(async () =>
        MasterCommand.ParseCount(await AskAsync(plans.Images, MasterCommand.Fill(job, approved: false), MasterCommand.CountSchema(), MasterCommand.CountQuestion, ct), plans.SectionCount), ct);

    public async Task<MaterialResult> BuildListAsync(Job job, PlanSet plans, IReadOnlyList<string> problems, CancellationToken ct) =>
        MasterCommand.ParseList(await AskAsync(plans.Images, MasterCommand.Fill(job, approved: true), MasterCommand.ListSchema(), MasterCommand.ListQuestion(problems), ct));
}

public class ClaudeCounter(string? key, string? model) : AiCounter("Claude", model ?? "claude-opus-5-6", key)
{
    protected override async Task<string> AskAsync(IReadOnlyList<PlanImage> images, string instructions, object schema, string question, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = Key, Timeout = TimeSpan.FromMinutes(20) };
        var content = new List<ContentBlockParam>();
        foreach (var i in images)
        {
            content.Add(new TextBlockParam { Text = i.Label });
            content.Add(new ImageBlockParam { Source = new Base64ImageSource { MediaType = MediaType.ImageJpeg, Data = Convert.ToBase64String(i.Jpeg) } });
        }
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
public abstract class HttpCounter(HttpClient http, string name, string model, string? key) : AiCounter(name, model, key)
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
{
    protected override async Task<string> AskAsync(IReadOnlyList<PlanImage> images, string instructions, object schema, string question, CancellationToken ct)
    {
        var content = images.SelectMany<PlanImage, object>(i => [new { type = "input_text", text = i.Label }, new { type = "input_image", image_url = "data:image/jpeg;base64," + Convert.ToBase64String(i.Jpeg), detail = "original" }])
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
{
    protected override async Task<string> AskAsync(IReadOnlyList<PlanImage> images, string instructions, object schema, string question, CancellationToken ct)
    {
        var input = images.SelectMany<PlanImage, object>(i => [new { type = "text", text = i.Label }, new { type = "image", data = Convert.ToBase64String(i.Jpeg), mime_type = "image/jpeg", resolution = "high" }])
            .Append(new { type = "text", text = question }).ToArray();
        var body = new Dictionary<string, object>
        {
            ["model"] = Model, ["store"] = false, ["system_instruction"] = instructions, ["input"] = input,
            ["generation_config"] = new { thinking_level = "high", max_output_tokens = 128000 },
            ["response_format"] = new { type = "text", mime_type = "application/json", schema }
        };
        // One reply holds at most 32K tokens, thinking included. The rest comes by sending the same request again with the token it gave.
        // Nothing is stored at Google, so the whole request goes each time.
        var answer = new StringBuilder();
        for (var part = 1; part <= MaxParts; part++)
        {
            using var doc = await PostAsync("https://generativelanguage.googleapis.com/v1beta/interactions", body,
                r => { r.Headers.Add("x-goog-api-key", Key); r.Headers.Add("Api-Revision", "2026-05-20"); }, Name, ct);
            var (text, next) = ReadPart(doc.RootElement);
            answer.Append(text);
            if (next is null) return answer.Length > 0 ? answer.ToString() : throw new CountException("Gemini gave no answer.");
            body["continuation_token"] = next;
        }
        throw new CountException($"Gemini did not finish its answer in {MaxParts} parts.");
    }

    public const int MaxParts = 8;

    /// <summary>The text of one reply, and the token to ask for the rest with, or null when it is finished.</summary>
    public static (string Text, string? Next) ReadPart(JsonElement root)
    {
        var status = root.GetProperty("status").GetString();
        string? next = null;
        if (status == "requires_continuation" && root.TryGetProperty("continuation_token", out var token)) next = token.GetString();
        if (status != "completed" && string.IsNullOrEmpty(next)) throw new CountException($"Gemini stopped early ({status}).");
        // A part can be all thinking and hold no text yet.
        var steps = root.TryGetProperty("steps", out var all) && all.ValueKind == JsonValueKind.Array ? all.EnumerateArray().ToList() : [];
        return (string.Concat(steps.Where(s => s.GetProperty("type").GetString() == "model_output" && s.TryGetProperty("content", out _))
            .SelectMany(s => s.GetProperty("content").EnumerateArray()).Where(c => c.GetProperty("type").GetString() == "text").Select(c => c.GetProperty("text").GetString())), next);
    }
}

/// <summary>Development only, when no real program has a key: made-up counts that disagree in places, so the screens can be tried. It never reads the plans.</summary>
public class DemoCounter(int number) : IPlanCounter
{
    public string Name => $"Demo {number}";
    public string Model => "made-up numbers";
    public bool IsConfigured => true;

    public Task<CountResult> CountAsync(Job job, PlanSet plans, CancellationToken ct) => Task.FromResult(MadeUp(number));

    public static CountResult MadeUp(int number)
    {
        var totals = Catalog.Items.ToDictionary(d => d.Code, _ => 0);
        foreach (var (code, count) in new[]
                 {
                     ("receptacle", 10 + number), ("receptacle_gfci", 4), ("receptacle_wp", 2), ("switch_1p", 6), ("switch_3w", 2), ("light_led_dry", number == 2 ? 7 : 8), ("light_wall", 2), ("fan_ceiling", 1), ("fan_exhaust", 1),
                     ("smoke_co", 2), ("box_1", 4), ("box_2", 2)
                 }) totals[code] = count;
        var symbols = Catalog.Counted.SelectMany(d => Enumerable.Repeat(d.Code, totals[d.Code])).Select((code, i) => new Symbol(i % SheetInfo.Sections + 1, 15 + i * 7 % 70, 20 + i * 11 % 60, code)).ToList();
        return new CountResult(totals, symbols, "Demo: these numbers are made up. The plans were not read.", []);
    }

    public Task<MaterialResult> BuildListAsync(Job job, PlanSet plans, IReadOnlyList<string> problems, CancellationToken ct) => Task.FromResult(PlainLists(job));

    /// <summary>One box, one plate and the devices of the approved count, with nothing looked up or estimated. For demos and tests.</summary>
    public static MaterialResult PlainLists(Job job)
    {
        var n = ApprovedCount.All(job);
        var lines = new List<MaterialLine>();
        void Add(MaterialList list, string category, string description, int quantity, string code = "", int gang = 0)
        {
            if (quantity > 0) lines.Add(new MaterialLine { List = list, Sort = lines.Count, Category = category, Description = description, Calculated = quantity, DeviceCode = code, Gang = gang });
        }
        foreach (var (gang, boxes) in ListCheck.GangBoxes(n)) Add(MaterialList.Rough, "gang_box", $"{gang}-gang box", boxes, gang: gang);
        Add(MaterialList.Rough, "weatherproof_box", "Weatherproof 1-gang box", n["receptacle_wp"]);
        Add(MaterialList.Rough, "fan_box", "Fan-rated ceiling box", n["fan_ceiling"] + n["fan_wired_light"] + n["fan_wired"]);
        Add(MaterialList.Rough, "wall_box", "Round wall box", n["light_wall"] + n["light_exterior"]);
        Add(MaterialList.Rough, "floor_box", "Floor box", n["receptacle_floor"]);
        Add(MaterialList.Rough, "popup_unit", "Counter pop-up unit", n["receptacle_popup"]);
        Add(MaterialList.Rough, "ceiling_outlet_box", "Box for ceiling receptacle", n["receptacle_ceiling"]);
        Add(MaterialList.Rough, "exhaust_fan", "Exhaust fan", n["fan_exhaust"], "fan_exhaust");
        foreach (var d in Catalog.Counted.Where(d => d.Code is not ("fan_exhaust" or "receptacle_popup") && !(ListCheck.OwnerSuppliesFixtures(job) && (d.Code.StartsWith("light_") || d.Code == "fan_ceiling")))) Add(MaterialList.Trim, "device", d.Name, n[d.Code], d.Code);
        foreach (var (gang, boxes) in ListCheck.GangBoxes(n)) Add(MaterialList.Trim, "plate", $"{gang}-gang plate", boxes, gang: gang);
        Add(MaterialList.Trim, "cover", "In-use cover", n["receptacle_wp"]);
        return new MaterialResult(lines, $"{MasterCommand.AsDrawn}\nDemo: made without an AI program.", new ListFacts([], "", "", ["Service, breakers and wire"]));
    }
}
