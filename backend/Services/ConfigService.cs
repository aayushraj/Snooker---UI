using System.Globalization;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record SaveTable(string? TableNumber, string? TableName, int TableRateId, int Status);
public record SaveRate(string? RateName, decimal RatePerMinute, int MinimumType, int MinimumMinutes, decimal MinimumAmount,
    int ChargeBy = ChargeCalculator.ByMinute, decimal RatePerFrame = 0);

/// <summary>Tables, rates and club settings.</summary>
public class ConfigService(Db db, TableRepository tables, SessionRepository sessions, SettingRepository settings, AuditRepository audit, Notifier notifier)
{
    public async Task<int> SaveTable(int? tableId, SaveTable input, CurrentUser me)
    {
        var number = Text.Required(input.TableNumber, "Table number", 10);
        var name = Text.Optional(input.TableName, "Table name", 50);
        if (input.Status is < TableStatus.InService or > TableStatus.OutOfOrder) throw AppException.Invalid("Choose a valid status.");

        var id = await db.InTransaction(async () =>
        {
            _ = await tables.FindRate(input.TableRateId) ?? throw AppException.Invalid("Choose a rate.");
            if ((await tables.List()).Any(t => t.TableNumber == number && t.TableId != tableId)) throw AppException.Conflict($"Table number {number} already exists.");
            if (tableId is not { } existing)
            {
                var created = await tables.Create(number, name, input.TableRateId, input.Status, Tokens.New(8), me.UserId);
                await audit.Write("SnookerTables", created, AuditAction.Insert, input, me.UserId);
                return created;
            }
            _ = await tables.Find(existing) ?? throw AppException.NotFound("Table not found.");
            if (input.Status != TableStatus.InService) await MustBeFree(existing);
            await tables.Update(existing, number, name, input.TableRateId, input.Status, me.UserId);
            await audit.Write("SnookerTables", existing, AuditAction.Update, input, me.UserId);
            return existing;
        });
        await notifier.Changed();
        return id;
    }

    public async Task DeleteTable(int tableId, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var table = await tables.Find(tableId) ?? throw AppException.NotFound("Table not found.");
            await MustBeFree(tableId);
            if (await tables.IsBooked(tableId)) throw AppException.Conflict("This table has reservations, or somebody is waiting for it. Change those first.");
            await tables.Update(tableId, table.TableNumber, table.TableName, table.TableRateId, 0, me.UserId);
            await audit.Write("SnookerTables", tableId, AuditAction.Delete, new { table.TableNumber }, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>Makes the printed QR code stop working and issues a new one.</summary>
    public Task ReplaceQr(int tableId, CurrentUser me) => db.InTransaction(async () =>
    {
        _ = await tables.Find(tableId) ?? throw AppException.NotFound("Table not found.");
        await tables.SetQrCode(tableId, Tokens.New(8), me.UserId);
        await audit.Write("SnookerTables", tableId, AuditAction.Update, new { qrCode = "replaced" }, me.UserId);
    });

    private async Task MustBeFree(int tableId)
    {
        if (await sessions.RunningOnTable(tableId) is not null) throw AppException.Conflict("A game is running on this table. Stop it first.");
    }

    public async Task SaveRate(int? rateId, SaveRate input, CurrentUser me)
    {
        if (input.ChargeBy is not (ChargeCalculator.ByMinute or ChargeCalculator.ByFrame)) throw AppException.Invalid("Choose how to charge.");
        bool byMinute = input.ChargeBy == ChargeCalculator.ByMinute, byFrame = !byMinute;
        if (byMinute && input.RatePerMinute is < 0 or > 100_000) throw AppException.Invalid("Enter a valid price per minute.");
        if (byFrame && (input.RatePerFrame is < 0 or > 1_000_000 || input.RatePerFrame != ChargeCalculator.Money(input.RatePerFrame))) throw AppException.Invalid("Enter a valid price per frame.");
        if (input.MinimumType is not (ChargeCalculator.MinimumByTime or ChargeCalculator.MinimumByAmount)) throw AppException.Invalid("Choose the kind of minimum.");
        if (input.MinimumMinutes is < 0 or > 1440 || input.MinimumAmount is < 0 or > 1_000_000) throw AppException.Invalid("Enter a valid minimum.");
        var rate = new TableRate
        {
            TableRateId = rateId ?? 0, RateName = Text.Required(input.RateName, "Rate name", 50), ChargeBy = input.ChargeBy,
            RatePerMinute = byMinute ? input.RatePerMinute : 0, RatePerFrame = byFrame ? input.RatePerFrame : 0, MinimumType = input.MinimumType,
            MinimumMinutes = byMinute && input.MinimumType == ChargeCalculator.MinimumByTime ? input.MinimumMinutes : 0,
            MinimumAmount = byMinute && input.MinimumType == ChargeCalculator.MinimumByAmount ? input.MinimumAmount : 0, Status = 1,
        };
        await db.InTransaction(async () =>
        {
            if (rateId is not null)
            {
                _ = await tables.FindRate(rateId.Value) ?? throw AppException.NotFound("Rate not found.");
                await tables.UpdateRate(rate, me.UserId);
            }
            else rate.TableRateId = await tables.CreateRate(rate, me.UserId);
            await audit.Write("TableRates", rate.TableRateId, rateId is null ? AuditAction.Insert : AuditAction.Update, input, me.UserId);
        });
        await notifier.Changed();
    }

    public Task DeleteRate(int rateId, CurrentUser me) => db.InTransaction(async () =>
    {
        var rate = await tables.FindRate(rateId) ?? throw AppException.NotFound("Rate not found.");
        if (await tables.RateInUse(rateId)) throw AppException.Conflict("A table still uses this rate.");
        rate.Status = 0;
        await tables.UpdateRate(rate, me.UserId);
        await audit.Write("TableRates", rateId, AuditAction.Delete, new { rate.RateName }, me.UserId);
    });

    public async Task SaveSettings(Dictionary<string, string?> input, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var known = (await settings.List()).ToDictionary(s => s.SettingKey);
            foreach (var (key, raw) in input)
            {
                if (!known.ContainsKey(key)) throw AppException.Invalid($"Unknown setting {key}.");
                var value = Clean(key, Text.Optional(raw, known[key].Description ?? key, 200));
                if (value == known[key].SettingValue) continue;
                await settings.Set(key, value, me.UserId);
                await audit.Write("SystemSettings", 0, AuditAction.Update, new { key, from = known[key].SettingValue, to = value }, me.UserId);
            }
        });
        await notifier.Changed();
    }

    private static string? Clean(string key, string? value) => key switch
    {
        SettingRepository.TaxRate => Number(value, 0, 100, "The tax rate must be between 0 and 100."),
        SettingRepository.ChargeBlock => Whole(value, 1, 60, "The charge block must be 1 to 60 minutes."),
        SettingRepository.RequestExpiry => Whole(value, 1, 120, "The request time limit must be 1 to 120 minutes."),
        SettingRepository.QueueClaim => Whole(value, 1, 60, "The time to accept an invitation must be 1 to 60 minutes."),
        SettingRepository.ReservationHold => Whole(value, 0, 240, "A reserved table can be kept free 0 to 240 minutes before."),
        SettingRepository.ReservationGrace => Whole(value, 1, 240, "The time a late customer is waited for must be 1 to 240 minutes."),
        SettingRepository.ReservationMaxDays => Whole(value, 1, 365, "Reservations must be possible 1 to 365 days ahead."),
        SettingRepository.PublicUrl => value is null || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            ? value?.TrimEnd('/') : throw AppException.Invalid("The web address must start with http:// or https://."),
        SettingRepository.Currency => value ?? throw AppException.Invalid("The currency is required."),
        SettingRepository.TimeZone => value is not null && TimeZoneInfo.TryFindSystemTimeZoneById(value, out _)
            ? value : throw AppException.Invalid("Unknown time zone."),
        _ => value,
    };

    private static string Number(string? value, decimal min, decimal max, string error) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max && decimal.Round(n, 2) == n
            ? n.ToString(CultureInfo.InvariantCulture) : throw AppException.Invalid(error);

    private static string Whole(string? value, int min, int max, string error) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= min && n <= max
            ? n.ToString(CultureInfo.InvariantCulture) : throw AppException.Invalid(error);
}
