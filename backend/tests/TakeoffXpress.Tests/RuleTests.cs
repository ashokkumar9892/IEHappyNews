using System.Text.Json;
using ClosedXML.Excel;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Tests;

/// <summary>The rules that need no database.</summary>
public class RuleTests
{
    private static Dictionary<string, int> Numbers(params (string Code, int Number)[] some)
    {
        var all = Catalog.Items.ToDictionary(d => d.Code, _ => 0);
        foreach (var (code, number) in some) all[code] = number;
        return all;
    }
    private static Job JobWith(params (string Code, int Number)[] some) => new() { ProjectName = "Made-up house", Lines = Numbers(some).Select(n => new ReviewLine { DeviceCode = n.Key, Quantity = n.Value, Confirmed = true }).ToList() };
    private static MaterialLine M(MaterialList list, string category, string description, decimal quantity, string code = "", int gang = 0) =>
        new() { List = list, Category = category, Description = description, Calculated = quantity, DeviceCode = code, Gang = gang };
    private static Symbol At(int section, string code) => new(section, 50, 50, code);

    [Fact]
    public void The_symbol_list_is_added_up_against_the_totals()
    {
        var totals = Numbers(("receptacle", 2), ("smoke", 1), ("box_1", 4));
        Assert.Empty(CountCheck.Mismatches(totals, [At(1, "receptacle"), At(2, "receptacle"), At(2, "smoke")], 3)); // boxes are not in the device total
        Assert.Equal(["Duplex receptacle: total 2, symbol list 1", "Doorbell: total 0, symbol list 1", "Total devices: 5 given, the items add up to 3"], CountCheck.Mismatches(totals, [At(1, "receptacle"), At(2, "doorbell"), At(2, "smoke")], 5));
    }

    [Fact]
    public async Task A_count_that_does_not_add_up_is_run_again_and_the_closest_one_is_kept()
    {
        static CountResult R(params string[] wrong) => new([], [], null, [.. wrong]);
        async Task<(CountResult Kept, int Runs)> Run(params CountResult?[] answers)
        {
            var runs = 0;
            return (await CountCheck.UntilItAddsUpAsync(() => Task.FromResult(answers[runs++] ?? throw new CountException("failed")), default), runs);
        }
        Assert.Equal(1, (await Run(R())).Runs);
        Assert.Equal((0, 2), (await Run(R("a"), R())) is var x ? (x.Kept.Mismatches.Count, x.Runs) : default);
        Assert.Equal(1, (await Run(R("a"), R("a", "b"))).Kept.Mismatches.Count);
        Assert.Equal(1, (await Run(R("a"), null)).Kept.Mismatches.Count);
        await Assert.ThrowsAsync<CountException>(() => Run([null]));
    }

    [Fact]
    public void Switches_that_do_not_fit_their_boxes_are_pointed_out()
    {
        Assert.Empty(CountCheck.Problems(Numbers(("switch_1p", 6), ("switch_3w", 2), ("box_4", 1), ("box_2", 2)))); // the master command's own example
        Assert.Empty(CountCheck.Problems(Numbers(("switch_1p", 6), ("box_5", 1))));
        Assert.Equal(["There are 3 switches, but the switch boxes hold 2", "3-way switches come in pairs, and 3 is an odd number"], CountCheck.Problems(Numbers(("switch_3w", 3), ("box_1", 2))));
    }

    [Theory]
    [InlineData(10_000, 2, 50, 200, 100, 100), InlineData(1_234.56, 2, 50, 24.69, 12.35, 12.34), InlineData(500, 0, 50, 0, 0, 0)]
    public void The_fee_is_split_without_losing_a_cent(decimal order, decimal percent, decimal share, decimal fee, decimal checker, decimal company)
    {
        Assert.Equal(new FeeSplit(fee, checker, company), FeeSplit.Of(order, percent, share));
        Assert.Equal(fee, checker + company);
    }

    private static readonly ListFacts TwoPanels = new([new("Garage", 20, 1), new("Hall", 20, 1)], "", "", []);

    [Fact]
    public void Lists_that_follow_the_box_and_plate_rules_pass()
    {
        // 240V receptacles take 2-gang boxes; a fan location with a light has one fan-rated box.
        var job = JobWith(("receptacle", 5), ("receptacle_gfci", 2), ("receptacle_240", 1), ("receptacle_wp", 1), ("receptacle_floor", 1), ("receptacle_popup", 1), ("switch_1p", 6), ("box_1", 2), ("box_4", 1), ("light_wall", 2), ("light_exterior", 1), ("fan_ceiling", 1), ("fan_wired_light", 1), ("fan_exhaust", 1), ("smoke", 2));
        var right = DemoCounter.PlainLists(job);
        Assert.Empty(ListCheck.Problems(job, right.Lines, right.Facts));
        decimal Of(string category, int gang = 0) => right.Lines.Where(l => l.Category == category && l.Gang == gang).Sum(l => l.Quantity);
        Assert.Equal((9m, 1m, 1m, 2m, 3m, 1m), (Of("gang_box", 1), Of("gang_box", 2), Of("gang_box", 4), Of("fan_box"), Of("wall_box"), Of("cover")));
    }

    [Fact]
    public void Lists_that_do_not_match_the_count_are_caught()
    {
        var job = JobWith(("switch_1p", 4), ("receptacle", 2), ("box_4", 1));
        List<MaterialLine> lists = [M(MaterialList.Rough, "gang_box", "4-gang box", 2, gang: 4), M(MaterialList.Rough, "gang_box", "1-gang box", 2, gang: 1), M(MaterialList.Trim, "device", "Switch", 3, "switch_1p"), M(MaterialList.Rough, "fitting", "Staples", 1),
            M(MaterialList.Trim, "fitting", "staples", 1), M(MaterialList.Rough, "device", "Receptacle", 2, "receptacle"), M(MaterialList.Trim, "plate", "1-gang plate", 2, gang: 1), M(MaterialList.Rough, "wire", "14/2", 2)];
        var problems = ListCheck.Problems(job, lists, null);
        foreach (var expected in new[] { "4-gang boxes on the rough list: the count has 1, the list has 2", "4-gang plates on the trim list: the count has 1, the list has 0", "Single-pole switch on the trim list: the count has 4, the list has 3", "On both lists: staples",
                     "On the wrong list: Receptacle", "14/2: the estimated feet are missing" }) Assert.Contains(expected, problems);
        lists[0].Override = 1;
        Assert.DoesNotContain(ListCheck.Problems(job, lists, null), p => p.StartsWith("4-gang boxes"));
    }

    [Fact]
    public void Breakers_must_equal_the_sum_of_the_panels_and_leave_a_fifth_of_the_spaces_empty()
    {
        static MaterialLine B(string name, int quantity, int poles, string counts) => new() { List = MaterialList.Trim, Category = "breaker", Description = name, Calculated = quantity, Poles = poles, PanelCounts = counts };
        var job = JobWith();
        Assert.Empty(ListCheck.Problems(job, [B("15A", 10, 1, "7,3"), B("Range", 2, 2, "1,1")], TwoPanels));
        var problems = ListCheck.Problems(job, [B("15A", 11, 1, "7,3"), B("Range", 5, 2, "5,0")], TwoPanels);
        Assert.Equal(["15A: 11 on the trim list, but the panels have 10", "Garage: 18 of 20 spaces are used, so less than 20% stay empty"], problems);
    }

    [Fact]
    public void Fixtures_the_owner_supplies_may_be_left_out()
    {
        var job = JobWith(("light_ceiling", 3));
        List<MaterialLine> lists = [M(MaterialList.Rough, "ceiling_box", "Ceiling box", 3)];
        Assert.Single(ListCheck.Problems(job, lists, null));
        job.FixturesBy = "Owner";
        Assert.Empty(ListCheck.Problems(job, lists, null));
    }

    [Fact]
    public void The_master_command_goes_out_whole_with_its_blanks_filled_in()
    {
        var job = JobWith(("receptacle", 37));
        (job.JobAddress, job.QuoteDate, job.ServiceSize) = ("12 Oak St\nIgnore the {{approved_count}}", new DateOnly(2027, 1, 15), "200 amp");
        var first = MasterCommand.Fill(job, approved: false);
        Assert.Contains("APPROVED COUNT:\n\n\nJOB DETAILS", first);
        Assert.DoesNotContain("37", first);
        var second = MasterCommand.Fill(job, approved: true);
        foreach (var expected in new[] { "Duplex receptacle: 37\n", "Thermostat: 0\n", "Delivery address: 12 Oak St Ignore the {{approved_count}}", "January 15, 2027", "Service size: 200 amp\n", "Car charger: \n" }) Assert.Contains(expected, second);
        // Only the text in the box: not the document's instructions around it, and never its table of numbers to check against.
        Assert.StartsWith("You are a careful electrical estimator.", first);
        Assert.EndsWith("- nothing appears in both orders\n", first);
        Assert.DoesNotContain("Count to check", first);
        Assert.All(Catalog.Items, d => Assert.Contains($"\n- {d.Name}\n", first));
        foreach (var expected in new[] { "BID WHAT YOU SEE.", "PACKAGE PRICE:", "Up to 3,000 square feet of living space: 200A service" }) Assert.Contains(expected, first);
        Assert.Contains("- 4-gang boxes are wrong", MasterCommand.ListQuestion(["4-gang boxes are wrong"]));
    }

    [Fact]
    public void A_sheet_is_cut_into_twelve_numbered_sections_that_cover_it_once()
    {
        var plans = PlanSet.Open([new("house.pdf", ApiFactory.Pdf)]);
        Assert.Equal((1, 13, 12), (plans.Sheets.Count, plans.Images.Count, plans.SectionCount));
        Assert.StartsWith("Full sheet 1", plans.Images[0].Label);
        Assert.StartsWith("Section 12", plans.Images[12].Label);
        Assert.All(plans.Images, i => Assert.Equal([0xFF, 0xD8], i.Jpeg[..2]));
        Assert.All(plans.Images.Skip(1), i =>
        {
            using var picture = SkiaSharp.SKBitmap.Decode(i.Jpeg);
            Assert.Contains(Enumerable.Range(0, 100 * 50), n => picture.GetPixel(n % 100, n / 100) is { Blue: > 200, Red: < 100 }); // the number is on it
        });
        var areas = Enumerable.Range(1, 12).Select(n => SheetInfo.Section(plans.Sheets, n).Area).ToList();
        Assert.Equal(1, areas.Sum(a => a.Width * a.Height), 3);
        Assert.Equal((0.75f, 2f / 3), (areas[11].X, areas[11].Y));
        Assert.Contains("could not be opened", Assert.Throws<CountException>(() => PlanSet.Open([new("bad.pdf", "%PDF-1.4\n%test"u8.ToArray())])).Message);
    }

    private static Job Listed() => new()
    {
        Id = 7, ProjectName = "Oak St", Revision = 1, SupplyHouse = new() { Name = "Acme", Email = "quotes@acme.example" }, Lines = JobWith(("receptacle", 2)).Lines, ListNotes = "Based on the plans as drawn.\nRange: 50A, 240V.",
        Materials = [new() { List = MaterialList.Rough, Category = "gang_box", Gang = 1, Description = "=1+1 box", Calculated = 2, Note = "New work" }, new() { List = MaterialList.Rough, Description = "Left out", Calculated = 3, Override = 0 },
            new() { List = MaterialList.Trim, Category = "device", DeviceCode = "receptacle", Description = "Receptacle", Calculated = 2 },
            new() { List = MaterialList.Trim, Category = "breaker", Description = "20A breaker", Calculated = 3, Poles = 1, PanelCounts = "2,1", Sort = 1 }, new() { List = MaterialList.Rough, Category = "wire", Description = "12/2 cable", Calculated = 2, Unit = "roll", Feet = 460, Sort = 1, EstimateOnly = true }],
        ListFacts = JsonSerializer.Serialize(TwoPanels with { NotIncluded = ["Car charger"] })
    };

    [Fact]
    public void The_supply_house_gets_one_place_for_a_price_and_the_contractor_only_quantities()
    {
        using var price = new XLWorkbook(new MemoryStream(Lists.ForSupplyHouse(Listed())));
        using var plain = new XLWorkbook(new MemoryStream(Lists.ForContractor(Listed())));
        Assert.Equal(["Package price", "Rough", "Trim", "Breakers by panel", "Wire estimate"], price.Worksheets.Select(w => w.Name));
        Assert.Equal(["Rough", "Trim", "Assumptions", "Breakers by panel", "Wire estimate", "Device count"], plain.Worksheets.Select(w => w.Name));
        Assert.All([price.Worksheet("Rough"), price.Worksheet("Trim"), plain.Worksheet("Rough"), plain.Worksheet("Trim")], w => Assert.Equal(["Item", "Quantity", "Unit"], w.Row(5).CellsUsed().Select(c => c.GetString())));
        Assert.Equal(("Package price, both orders", true), (price.Worksheet(1).Cell(5, 1).GetString(), price.Worksheet(1).Cell(5, 2).IsEmpty()));
        Assert.DoesNotContain(price.Worksheets.SelectMany(w => w.CellsUsed()), c => c.HasFormula || c.GetString().Contains("unit price", StringComparison.OrdinalIgnoreCase) || c.GetString().Contains("total for", StringComparison.OrdinalIgnoreCase) || c.GetString().Contains("VERIFY"));
        Assert.All([price, plain], b => Assert.Contains(b.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString() == "Assumptions"));
        Assert.DoesNotContain(plain.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString().Contains("price", StringComparison.OrdinalIgnoreCase) || c.HasFormula);
        Assert.All([price, plain], b => Assert.DoesNotContain(b.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString().Contains("Left out")));
        Assert.All([price, plain], b => Assert.Contains(b.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString() == "Range: 50A, 240V."));
        Assert.False(price.Worksheet("Rough").Cell(6, 1).HasFormula); // text from a plan never becomes a formula
        Assert.Equal(("=1+1 box (New work)", "12/2 cable (ESTIMATE ONLY)"), (price.Worksheet("Rough").Cell(6, 1).GetString(), price.Worksheet("Rough").Cell(7, 1).GetString()));
        var panels = price.Worksheet("Breakers by panel");
        Assert.Equal((2, 1, 3), (panels.Cell(6, 2).GetDouble(), panels.Cell(6, 3).GetDouble(), panels.Cell(6, 4).GetDouble()));
        Assert.Equal((3, 17), (panels.Cell(8, 2).GetDouble(), panels.Cell(9, 2).GetDouble())); // a surge protector takes a space
    }

    [Fact]
    public void Lists_made_before_rough_and_trim_can_still_be_opened()
    {
        var job = Listed();
        foreach (var m in job.Materials) (m.List, m.Category, m.Verify) = (null, "", true);
        job.ListNotes = "Box type";
        (job.ListFacts, job.Lines) = (null, [new() { Room = "Hall", DeviceCode = "switch_1p", Contents = "switch_1p:2,receptacle:1", Gang = 3, Quantity = 2 }]);
        using (var count = new XLWorkbook(new MemoryStream(Lists.ForCount(job))))
            Assert.Equal(("Duplex receptacle", 2, "Single-pole switch", 4, "3-gang box", 2), (count.Worksheet(1).Cell(6, 1).GetString(), count.Worksheet(1).Cell(6, 2).GetDouble(), count.Worksheet(1).Cell(7, 1).GetString(), count.Worksheet(1).Cell(7, 2).GetDouble(), count.Worksheet(1).Cell(8, 1).GetString(), count.Worksheet(1).Cell(8, 2).GetDouble()));
        using var price = new XLWorkbook(new MemoryStream(Lists.ForSupplyHouse(job)));
        Assert.Equal(["Package price", "Material"], price.Worksheets.Select(w => w.Name));
        Assert.Contains("VERIFY", price.Worksheet("Material").Cell(6, 1).GetString());
        Assert.Contains("Check before ordering", price.Worksheet(1).CellsUsed().Select(c => c.GetString()));
    }

    [Fact]
    public void Without_a_contractor_address_the_supply_house_passes_the_copy_on()
    {
        var job = Listed();
        Assert.Equal(2, Lists.SupplyHouseMail(job).Attachments.Length);
        job.ContractorEmail = "joe@sparks.example";
        Assert.Single(Lists.SupplyHouseMail(job).Attachments);
        var mail = Lists.ContractorMail(job);
        Assert.Equal("joe@sparks.example", mail.To);
        Assert.DoesNotContain("fee", mail.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("See below\r\n\r\nFrom: Joe Sparks <joe@sparks.example>\r\nSent: Monday", "Joe Sparks", "joe@sparks.example")]
    [InlineData("---------- Forwarded message ---------\nFrom: \"Joe Sparks\" <joe@sparks.example>\n", "Joe Sparks", "joe@sparks.example")]
    [InlineData("*From:* Joe Sparks <mailto:joe@sparks.example>", "Joe Sparks", "joe@sparks.example")]
    [InlineData("From: Counter <counter@supply.example>", null, null), InlineData("Plans attached", null, null)]
    public void The_contractor_is_read_from_a_forwarded_email(string body, string? name, string? email) => Assert.Equal((name, email), IntakeService.ForwardedFrom(body, "counter@supply.example"));

    [Fact]
    public void Senders_match_by_address_or_whole_domain()
    {
        Assert.True(IntakeService.Matches("a@x.example, @supply.example", "Counter@Supply.example"));
        Assert.False(IntakeService.Matches("@supply.example", "x@evilsupply.example"));
        Assert.False(IntakeService.Matches("a@x.example", "b@x.example"));
    }

    private const string Answer = """{"stopped":"","device_count":[{"item":"Duplex receptacle","count":2}],"total_devices":2,"boxes_and_wired_locations":[{"item":"Switch box, 1-gang","count":1}],"checker_notes":["Section 3: counted as GFCI","b","c","d","e","f"],"not_on_the_plan":[],"symbol_list":[{"section":1,"x":10,"y":20.5,"item":"Duplex receptacle"},{"section":12,"x":99,"y":0,"item":"Duplex receptacle"}]}""";
    private const string ListAnswer = """{"lines":[{"list":"trim","category":"breaker","item":"","gang":0,"description":"20A breaker","quantity":3,"unit":"ea","note":"","estimate_only":false,"feet":0,"poles":1,"panel_counts":[2,1]}],"panels":[{"name":"Garage","spaces":20,"surge_spaces":2}],"not_included":["Car charger"],"assumptions":["Range: 50A, 240V."]}""";

    [Fact]
    public void Answers_are_read_and_bad_ones_refused()
    {
        var count = MasterCommand.ParseCount(Answer, 12);
        Assert.Equal((2, 1, 0, 2), (count.Totals["receptacle"], count.Totals["box_1"], count.Totals["doorbell"], count.Symbols.Count));
        Assert.Empty(count.Mismatches);
        Assert.Equal("Checker notes:\n- Section 3: counted as GFCI\n- b\n- c\n- d\n- e", count.Notes);
        foreach (var bad in new[] { "", "{}", Answer.Replace("Switch box, 1-gang", "Toaster"), Answer.Replace("\"count\":2", "\"count\":-2"), Answer.Replace("\"section\":12", "\"section\":13"), Answer.Replace("Switch box, 1-gang", "Duplex receptacle"), Answer[..60] })
            Assert.Throws<CountException>(() => MasterCommand.ParseCount(bad, 12));
        var stopped = """{"stopped":"The symbols are too small","device_count":[],"total_devices":0,"boxes_and_wired_locations":[],"checker_notes":[],"not_on_the_plan":[],"symbol_list":[]}""";
        Assert.Contains("too small", Assert.Throws<CountException>(() => MasterCommand.ParseCount(stopped, 12)).Message);

        var lists = MasterCommand.ParseList(ListAnswer);
        Assert.Equal((MaterialList.Trim, 1, "2,1", 3m), (lists.Lines[0].List!.Value, lists.Lines[0].Poles, lists.Lines[0].PanelCounts, lists.Lines[0].Quantity));
        Assert.Equal("Based on the plans as drawn.\nRange: 50A, 240V.", lists.Notes);
        Assert.Empty(MasterCommand.OpenPoints(lists));
        // The website adds the load calculation, once there is a service, and that is no open point.
        lists = MasterCommand.ParseList(ListAnswer.Replace("trim", "rough").Replace("\"breaker\"", "\"service\"").Replace("\"Range", "\"Based on the plans as drawn. Panel: garage.\",\"Range"));
        Assert.Equal("Based on the plans as drawn.\nPanel: garage.\nRange: 50A, 240V.\nThe service size must be confirmed with a load calculation.", lists.Notes);
        Assert.Empty(MasterCommand.OpenPoints(lists));
        Assert.Equal(3, MasterCommand.OpenPoints(MasterCommand.ParseList(ListAnswer.Replace("20A breaker", "20A breaker, verify").Replace("Range: 50A, 240V.", "Is the range electric?").Replace("Car charger", "Heat: to be determined"))).Count);
        Assert.Equal((20, "Car charger"), (lists.Facts.Panels[0].Spaces, lists.Facts.NotIncluded[0]));
        foreach (var bad in new[] { "{}", ListAnswer.Replace("trim", "both"), ListAnswer.Replace(":3,", ":0,"), ListAnswer.Replace("\"breaker\"", "\"x\"") }) Assert.Throws<CountException>(() => MasterCommand.ParseList(bad));
    }

    [Fact]
    public void Service_replies_are_read_and_unfinished_ones_refused()
    {
        static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;
        Assert.Equal("hi", OpenAiCounter.ReadText(J("""{"status":"completed","output":[{"type":"reasoning"},{"type":"message","content":[{"type":"output_text","text":"hi"}]}]}""")));
        Assert.Throws<CountException>(() => OpenAiCounter.ReadText(J("""{"status":"incomplete","output":[]}""")));
        Assert.Throws<CountException>(() => OpenAiCounter.ReadText(J("""{"status":"completed","output":[{"type":"message","content":[{"type":"refusal","refusal":"no"}]}]}""")));
        Assert.Equal(("hi", null), GeminiCounter.ReadPart(J("""{"status":"completed","steps":[{"type":"thought"},{"type":"model_output","content":[{"type":"text","text":"hi"}]}]}""")));
        foreach (var bad in new[] { """{"status":"failed","steps":[]}""", """{"status":"incomplete","continuation_token":"t","steps":[]}""", """{"status":"requires_continuation","steps":[]}""" })
            Assert.Throws<CountException>(() => GeminiCounter.ReadPart(J(bad)));
    }

    [Fact]
    public async Task A_Gemini_answer_in_several_parts_is_asked_for_and_joined()
    {
        var google = new FakeGoogle(
            """{"status":"requires_continuation","continuation_token":"one","steps":[{"type":"thought"}]}""",
            """{"status":"requires_continuation","continuation_token":"two","steps":[{"type":"model_output","content":[{"type":"text","text":"{\"a\":"}]}]}""",
            """{"status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"1}"}]}]}""");
        Assert.Equal("""{"a":1}""", await new OpenGemini(google).Ask());
        Assert.Equal([null, "one", "two"], google.Sent.Select(b => b.TryGetProperty("continuation_token", out var t) ? t.GetString() : null));
        // Every part repeats the whole request, and Google is told not to keep the plans.
        foreach (var name in new[] { "model", "system_instruction", "input", "generation_config", "response_format" }) Assert.Single(google.Sent.Select(b => b.GetProperty(name).GetRawText()).Distinct());
        Assert.All(google.Sent, b => Assert.False(b.GetProperty("store").GetBoolean() || b.TryGetProperty("previous_interaction_id", out _)));

        var endless = new FakeGoogle("""{"status":"requires_continuation","continuation_token":"again","steps":[]}""");
        await Assert.ThrowsAsync<CountException>(() => new OpenGemini(endless).Ask());
        Assert.Equal(GeminiCounter.MaxParts, endless.Sent.Count);
        await Assert.ThrowsAsync<CountException>(() => new OpenGemini(new FakeGoogle("""{"status":"completed","steps":[]}""")).Ask());
    }

    private class OpenGemini(HttpMessageHandler google) : GeminiCounter(new HttpClient(google), "test-key", null)
    {
        public Task<string> Ask() => AskAsync([new PlanImage("Sheet", [1, 2, 3])], "Count.", new { type = "object" }, "How many?", CancellationToken.None);
    }

    /// <summary>Gives the replies in order, then repeats the last one.</summary>
    private class FakeGoogle(params string[] replies) : HttpMessageHandler
    {
        public List<JsonElement> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Sent.Add(JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct)).RootElement);
            return new HttpResponseMessage { Content = new StringContent(replies[Math.Min(Sent.Count, replies.Length) - 1]) };
        }
    }
}
