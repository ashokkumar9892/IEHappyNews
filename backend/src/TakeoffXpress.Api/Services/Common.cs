using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Primitives;

namespace TakeoffXpress.Api.Services;

/// <summary>An expected problem, with a message that is safe and useful to show.</summary>
public class AppException(string message, int statusCode = 400) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>TakeoffXpress's settings: the "TakeoffXpress" section, read as if it were the whole configuration.</summary>
public sealed class TakeoffConfig(IConfiguration section) : IConfiguration
{
    public string? this[string key] { get => section[key]; set => section[key] = value; }
    public IConfigurationSection GetSection(string key) => section.GetSection(key);
    public IEnumerable<IConfigurationSection> GetChildren() => section.GetChildren();
    public IChangeToken GetReloadToken() => section.GetReloadToken();
}

public class TakeoffSettings(TakeoffConfig config)
{
    /// <summary>Public website address, without a trailing slash. Used in the links we email.</summary>
    public string PublicUrl { get; } = config["App:PublicUrl"] is { Length: > 0 } u ? u.TrimEnd('/') : throw new InvalidOperationException("App:PublicUrl must be configured.");
    /// <summary>Without it the incoming-mail webhook is switched off.</summary>
    public string? WebhookPassword { get; } = config["App:WebhookPassword"] is { Length: > 0 } p ? p : null;
    /// <summary>The address supply houses forward plans to. Only shown to staff.</summary>
    public string? InboundAddress { get; } = config["App:InboundAddress"] is { Length: > 0 } a ? a : null;
}

public static class Text
{
    public static string? Cut(string? value, int max)
    {
        value = value?.Trim();
        return string.IsNullOrEmpty(value) ? null : value.Length <= max ? value : value[..max];
    }

    public static bool IsEmail(string? value) =>
        value is { Length: > 3 and <= 254 } && !value.Any(char.IsWhiteSpace) && MailAddress.TryCreate(value, out var a) && a.Address == value && a.Host.Contains('.');

    /// <summary>Constant-time comparison.</summary>
    public static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(a)), SHA256.HashData(Encoding.UTF8.GetBytes(b)));
}

public record FeeSplit(decimal Fee, decimal Checker, decimal Company)
{
    /// <summary>A $10,000 order at 2% and a half share: a $200 fee, $100 to the checker, $100 to the company. An odd cent goes to one side, never lost.</summary>
    public static FeeSplit Of(decimal orderAmount, decimal feePercent, decimal checkerSharePercent)
    {
        var fee = Math.Round(orderAmount * feePercent / 100m, 2, MidpointRounding.AwayFromZero);
        var checker = Math.Round(fee * checkerSharePercent / 100m, 2, MidpointRounding.AwayFromZero);
        return new FeeSplit(fee, checker, fee - checker);
    }
}

/// <summary>Plans on disk, outside anything the web server serves. They are read only through the signed-in job pages.</summary>
public class PlanStore(string folder)
{
    public async Task<string> SaveAsync(byte[] content, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        var name = $"{Guid.NewGuid():N}.pdf";
        await File.WriteAllBytesAsync(Path.Combine(folder, name), content, ct);
        return name;
    }

    public Task<byte[]> ReadAsync(string storedName, CancellationToken ct) => File.ReadAllBytesAsync(PathOf(storedName), ct);
    public string PathOf(string storedName) => Path.Combine(folder, Path.GetFileName(storedName));
    public void Delete(string storedName) => File.Delete(PathOf(storedName));
}
