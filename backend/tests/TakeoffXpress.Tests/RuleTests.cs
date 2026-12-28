using System.Text.Json;
using ClosedXML.Excel;
using TakeoffXpress.Api.Data;
using TakeoffXpress.Api.Services;

namespace TakeoffXpress.Tests;

/// <summary>The rules that need no database.</summary>
public class RuleTests
{
    private static CountRun Run(string counter, params (string Room, string Device, int Quantity)[] lines) => new()
    {
        Counter = counter, Status = RunStatus.Succeeded, Lines = lines.Select(l => new CountLine { Room = l.Room, DeviceCode = l.Device, Quantity = l.Quantity }).ToList()
    };

    [Theory]
    [InlineData("BEDROOM #2", "Bedroom 02", true), InlineData("Bdrm2", "Bedroom 2", true), InlineData("Master Bath", "PRIMARY BATHROOM", true)]
    [InlineData("Bedroom 2", "Bedroom 3", false), InlineData("Bedroom 2", "Bedroom 2 Closet", false), InlineData("Level 1 Hall", "Level 2 Hall", false)]
    public void Room_names_match_only_when_they_mean_the_same_room(string a, string b, bool same) => Assert.Equal(same, Comparison.RoomKey(a) == Comparison.RoomKey(b));

    [Fact]
    public void Equal_counts_are_not_flagged()
    {
        var line = Assert.Single(Comparison.Compare([Run("A", ("Kitchen", "receptacle", 4)), Run("B", ("KITCHEN", "receptacle", 4)), Run("C", ("Kitchen", "receptacle", 4))]));
        Assert.Equal((4, null), (line.Quantity, line.Flag));
    }

    [Fact]
    public void A_room_written_two_ways_is_shown_under_one_name()
    {
        List<CountRun> runs = [Run("A", ("BEDROOM #1", "receptacle", 4)), Run("B", ("Bedroom 1", "receptacle", 4), ("Bedroom 1", "smoke_co", 1))];
        Assert.Equal("BEDROOM #1", Assert.Single(Comparison.Compare(runs).Select(l => l.Room).Distinct()));
        var job = new Job { Lines = [new() { Room = "Bdrm 1", DeviceCode = "panel", Quantity = 1, AddedByChecker = true, Confirmed = true }] };
        Comparison.Apply(job, Comparison.Compare(runs));
        Assert.Equal("Bdrm 1", Assert.Single(job.Lines.Select(l => l.Room).Distinct()));
    }

    [Fact]
    public void Two_against_one_is_flagged_with_the_majority_and_a_three_way_split_gives_no_number()
    {
        var lines = Comparison.Compare([Run("A", ("Kitchen", "receptacle", 4), ("Hall", "switch_1p", 1)), Run("B", ("Kitchen", "receptacle", 5), ("Hall", "switch_1p", 2)), Run("C", ("Kitchen", "receptacle", 4), ("Hall", "switch_1p", 3))]);
        Assert.All(lines, l => Assert.NotNull(l.Flag));
        Assert.Equal(4, lines.Single(l => l.Room == "Kitchen").Quantity);
        Assert.Null(lines.Single(l => l.Room == "Hall").Quantity);
    }

    [Fact]
    public void A_line_one_program_missed_counts_as_zero_for_it()
    {
        var line = Assert.Single(Comparison.Compare([Run("A", ("Hall", "smoke_co", 1)), Run("B", ("Hall", "smoke_co", 1)), Run("C")]));
        Assert.Equal(1, line.Quantity);
        Assert.Contains("C 0", line.Flag);
    }

    [Fact]
    public void An_unsure_program_flags_a_line_even_when_all_agree()
    {
        var unsure = Run("C", ("Hall", "smoke_co", 1));
        (unsure.Lines[0].Unsure, unsure.Lines[0].Note) = (true, "blurred, E2");
        Assert.Contains("blurred, E2", Assert.Single(Comparison.Compare([Run("A", ("Hall", "smoke_co", 1)), Run("B", ("Hall", "smoke_co", 1)), unsure])).Flag);
    }

    [Fact]
    public void Failed_programs_are_left_out_and_a_lone_count_is_always_flagged()
    {
        var failed = new CountRun { Counter = "B", Status = RunStatus.Failed };
        Assert.Contains("Only A", Assert.Single(Comparison.Compare([Run("A", ("Hall", "smoke_co", 1)), failed])).Flag);
        Assert.Null(Assert.Single(Comparison.Compare([Run("A", ("Hall", "smoke_co", 1)), failed, Run("C", ("Hall", "smoke_co", 1))])).Flag);
    }

    [Fact]
    public void A_later_count_keeps_checked_numbers_and_asks_again_only_when_it_disagrees()
    {
        var job = new Job
        {
            Lines =
            [
                new() { Room = "Kitchen", DeviceCode = "receptacle", Quantity = 4, Flag = "old", Confirmed = true }, new() { Room = "Hall", DeviceCode = "switch_1p", Quantity = 9, Flag = "old", Confirmed = true },
                new() { Room = "Attic", DeviceCode = "receptacle", Quantity = 1, AddedByChecker = true, Confirmed = true }, new() { Room = "Gone", DeviceCode = "receptacle", Quantity = 1, Flag = "old" }
            ]
        };
        Comparison.Apply(job, Comparison.Compare([Run("A", ("Kitchen", "receptacle", 4), ("Hall", "switch_1p", 2)), Run("B", ("Kitchen", "receptacle", 4), ("Hall", "switch_1p", 2))]));
        Assert.Equal(["Attic", "Hall", "Kitchen"], job.Lines.Select(l => l.Room).Order());
        Assert.True(job.Lines.Single(l => l.Room == "Kitchen").Confirmed);
        var hall = job.Lines.Single(l => l.Room == "Hall");
        Assert.Equal((9, false), (hall.Quantity!.Value, hall.Confirmed));
        Assert.Contains("You had entered 9", hall.Flag);
    }

    [Theory]
    [InlineData(10_000, 2, 50, 200, 100, 100), InlineData(1_234.56, 2, 50, 24.69, 12.35, 12.34), InlineData(500, 0, 50, 0, 0, 0)]
    public void The_fee_is_split_without_losing_a_cent(decimal order, decimal percent, decimal share, decimal fee, decimal checker, decimal company)
    {
        Assert.Equal(new FeeSplit(fee, checker, company), FeeSplit.Of(order, percent, share));
        Assert.Equal(fee, checker + company);
    }

    [Fact]
    public void Materials_are_rounded_up_to_how_they_are_sold_and_keep_the_checkers_numbers()
    {
        var job = new Job { Lines = [new() { Room = "A", DeviceCode = "receptacle", Quantity = 7 }, new() { Room = "B", DeviceCode = "receptacle", Quantity = 6 }, new() { Room = "B", DeviceCode = "other", Description = "EV charger", Quantity = 1 }] };
        void Rebuild() => MaterialBuilder.Rebuild(job, Catalog.Recipes, Catalog.Materials);
        MaterialLine Cable() => job.Materials.Single(m => m.Description.StartsWith("NM-B cable 12/2"));
        Rebuild();
        Assert.Equal(500, Cable().Quantity); // 13 x 20 ft = 260 ft, sold in 250 ft coils
        Assert.Equal(13, job.Materials.Single(m => m.MaterialId == 1).Quantity);
        Assert.Equal(1, job.Materials.Single(m => m.Description == "EV charger").Quantity);
        Cable().Override = 750;
        job.Lines[0].Quantity = 1;
        Rebuild();
        Assert.Equal((250, 750), (Cable().Calculated, Cable().Quantity));
        Assert.Equal(7, job.Materials.Single(m => m.MaterialId == 1).Quantity);
    }

    [Fact]
    public void Every_catalog_device_has_a_recipe() =>
        Assert.Equal(Catalog.Devices.Select(d => d.Code).Where(c => c != Catalog.Other).Order(), Catalog.Recipes.Select(r => r.DeviceCode).Distinct().Order());

    private static Job Listed() => new()
    {
        Id = 7, ProjectName = "Oak St", Revision = 1, SupplyHouse = new() { Name = "Acme", Email = "quotes@acme.example" }, Lines = [new() { Room = "=Kitchen", DeviceCode = "receptacle", Quantity = 2 }],
        Materials = [new() { MaterialId = 1, Description = "=1+1 receptacle", Calculated = 2 }, new() { MaterialId = 2, Description = "Left out", Calculated = 3, Override = 0 }]
    };

    [Fact]
    public void The_supply_house_gets_places_for_prices_and_the_contractor_only_quantities()
    {
        var devices = Catalog.Devices.ToDictionary(d => d.Code);
        using var price = new XLWorkbook(new MemoryStream(Lists.ForSupplyHouse(Listed())));
        using var plain = new XLWorkbook(new MemoryStream(Lists.ForContractor(Listed(), devices)));
        Assert.Contains("Unit price", price.Worksheet(1).CellsUsed().Select(c => c.GetString()));
        Assert.DoesNotContain(plain.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString().Contains("price", StringComparison.OrdinalIgnoreCase) || c.HasFormula);
        Assert.All([price, plain], b => Assert.DoesNotContain(b.Worksheets.SelectMany(w => w.CellsUsed()), c => c.GetString().Contains("Left out")));
        Assert.False(price.Worksheet(1).Cell(6, 1).HasFormula); // text from a plan never becomes a formula
        price.Worksheet(1).Cell(6, 4).Value = 1.5;
        price.RecalculateAllFormulas();
        Assert.Equal(3, price.Worksheet(1).Cell(7, 5).GetDouble());
    }

    [Fact]
    public void Without_a_contractor_address_the_supply_house_passes_the_copy_on()
    {
        var devices = Catalog.Devices.ToDictionary(d => d.Code);
        var job = Listed();
        Assert.Equal(2, Lists.SupplyHouseMail(job, devices).Attachments.Length);
        job.ContractorEmail = "joe@sparks.example";
        Assert.Single(Lists.SupplyHouseMail(job, devices).Attachments);
        var mail = Lists.ContractorMail(job, devices);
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

    private const string Answer = """{"rooms":[{"room":"Kitchen","items":[{"device":"receptacle","description":"","quantity":4,"unsure":false,"note":""},{"device":"panel","description":"","quantity":0,"unsure":false,"note":""}]}],"notes":"ok"}""";

    [Fact]
    public void Answers_are_read_and_bad_ones_refused()
    {
        Assert.Equal(4, Assert.Single(CountingPrompt.Parse(Answer, Catalog.Devices).Lines).Quantity);
        foreach (var bad in new[] { "", "{}", Answer.Replace("receptacle", "toaster"), Answer.Replace(":4,", ":-4,"), Answer[..60] }) Assert.Throws<CountException>(() => CountingPrompt.Parse(bad, Catalog.Devices));
    }

    [Fact]
    public void Service_replies_are_read_and_unfinished_ones_refused()
    {
        static JsonElement J(string s) => JsonDocument.Parse(s).RootElement;
        Assert.Equal("hi", OpenAiCounter.ReadText(J("""{"status":"completed","output":[{"type":"reasoning"},{"type":"message","content":[{"type":"output_text","text":"hi"}]}]}""")));
        Assert.Throws<CountException>(() => OpenAiCounter.ReadText(J("""{"status":"incomplete","output":[]}""")));
        Assert.Throws<CountException>(() => OpenAiCounter.ReadText(J("""{"status":"completed","output":[{"type":"message","content":[{"type":"refusal","refusal":"no"}]}]}""")));
        Assert.Equal("hi", GeminiCounter.ReadText(J("""{"status":"completed","steps":[{"type":"thought"},{"type":"model_output","content":[{"type":"text","text":"hi"}]}]}""")));
        Assert.Throws<CountException>(() => GeminiCounter.ReadText(J("""{"status":"failed","steps":[]}""")));
    }
}
