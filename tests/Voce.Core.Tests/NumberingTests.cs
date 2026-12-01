using Voce.Core.Data;
using Voce.Core.Models;
using Voce.Core.Services;

namespace Voce.Core.Tests;

public class NumberingTests
{
    private static readonly DateOnly Day = new(2026, 11, 17);

    [Theory]
    [InlineData("{YYYY}-{MM}-{DD}-{N:3}", 5, "2026-11-17-005", "2026-11-17-#")]
    [InlineData("{X:4}", 255, "00FF", "#")]
    [InlineData("INV{YY}{MM}/{N}", 12, "INV2611/12", "INV2611/#")]
    [InlineData("{yyyy}-{n:2}", 3, "2026-03", "2026-#")]
    [InlineData("INV/{YYYY}/{N:3}", 7, "INV/2026/007", "INV/2026/#")]
    public void Renders_number_and_scope(string pattern, long counter, string number, string scope)
    {
        var f = new InvoiceNumberFormat(pattern);
        Assert.Null(InvoiceNumberFormat.Validate(pattern));
        Assert.Equal(number, f.Number(Day, counter));
        Assert.Equal(scope, f.Scope(Day));
        Assert.Equal(counter, f.ParseCounter(number, Day));
    }

    [Theory]
    [InlineData("{YYYY}-{MM}")]          // no counter
    [InlineData("{N}-{X}")]              // two counters
    [InlineData("{YYYY}-{Q}-{N}")]       // unknown token
    [InlineData("No#{N}")]               // '#' is reserved
    public void Rejects_bad_patterns(string pattern) => Assert.NotNull(InvoiceNumberFormat.Validate(pattern));

    [Fact]
    public void Hash_is_six_hex_characters_of_the_rendered_number()
    {
        var f = new InvoiceNumberFormat(InvoiceNumberFormat.DefaultPattern, Hash: true);
        var n = f.Number(Day, 1);
        Assert.Equal(InvoiceNumberFormat.HashOf("2026-11-17-001"), n);
        Assert.Matches("^[0-9A-F]{6}$", n);
        Assert.NotEqual(n, f.Number(Day, 2));
    }

    private static Invoice Draft(TestDb t, DateOnly date)
    {
        var profile = new ProfileRepository(t.Db).GetDefault();
        var employer = new EmployerRepository(t.Db).GetAll().First();
        return InvoiceService.NewDraft(profile, employer, employer.Events.First(), date, date);
    }

    [Fact]
    public void Hex_global_counter_never_resets_and_preview_does_not_consume()
    {
        using var t = new TestDb(seed: true);
        var svc = new InvoiceService(t.Db);
        svc.Settings.NumberFormat = new InvoiceNumberFormat("{X:4}");

        Assert.Equal("0001", svc.Invoices.PreviewNextNumber(Day));
        Assert.Equal("0001", svc.Invoices.PreviewNextNumber(Day));
        var a = Draft(t, Day); svc.CreateAndGenerate(a);
        var b = Draft(t, Day.AddDays(40)); svc.CreateAndGenerate(b);
        Assert.Equal(["0001", "0002"], new[] { a.Number, b.Number });
    }

    [Fact]
    public void Switching_back_to_a_used_scope_skips_existing_numbers()
    {
        using var t = new TestDb(seed: true);
        var svc = new InvoiceService(t.Db);
        var a = Draft(t, Day); svc.CreateAndGenerate(a);
        Assert.Equal("2026-11-17-001", a.Number);

        // A pattern whose numbers look the same but uses a different scope must still not collide.
        svc.Settings.NumberFormat = new InvoiceNumberFormat("2026-11-17-{N:3}");
        var b = Draft(t, Day); svc.CreateAndGenerate(b);
        Assert.Equal("2026-11-17-002", b.Number);
    }

    [Fact]
    public void Hashed_numbers_are_unique()
    {
        using var t = new TestDb(seed: true);
        var svc = new InvoiceService(t.Db);
        svc.Settings.NumberFormat = new InvoiceNumberFormat("{N}", Hash: true);
        var nums = Enumerable.Range(0, 5).Select(_ => { var i = Draft(t, Day); svc.CreateAndGenerate(i); return i.Number; }).ToList();
        Assert.Equal(5, nums.Distinct().Count());
        Assert.All(nums, n => Assert.Matches("^[0-9A-F]{6}$", n));
    }
}
