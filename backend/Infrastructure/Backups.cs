using Dapper;

namespace SnookerClubApi.Infrastructure;

/// <summary>
/// Saves the database to a folder every few hours while the app runs, so it also works on a PC that is switched off at night.
/// Off unless Backup:Folder is set. SQL Server writes the file, so both it and the app need rights to the folder.
/// </summary>
public class Backups(ConnectionFactory factory, IConfiguration configuration, TimeProvider time, ILogger<Backups> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromHours(4), Check = TimeSpan.FromMinutes(10), LateAfter = TimeSpan.FromHours(24);
    private const int KeepDays = 30;
    private const string Prefix = "SnookerClub-", Pattern = Prefix + "*.bak";

    private readonly string? _folder = configuration["Backup:Folder"], _copyTo = configuration["Backup:CopyTo"];
    private volatile string? _problem;

    /// <summary>What the owner should know; null when this installation makes no backups.</summary>
    public object? Status()
    {
        if (string.IsNullOrEmpty(_folder)) return null;
        var last = Newest()?.LastWriteTimeUtc;
        var problem = _problem ?? (last is not null && time.GetUtcNow() - last > LateAfter ? "No backup was made in the last day." : null);
        return new { LastAt = last, Problem = problem };
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (string.IsNullOrEmpty(_folder)) return;
        using var timer = new PeriodicTimer(Check, time);
        do
        {
            try
            {
                if (Newest() is not { } last || time.GetUtcNow() - last.LastWriteTimeUtc >= Every) await Make(stop);
                _problem = null;
                Copy();
            }
            catch (Exception e) when (!stop.IsCancellationRequested) // tried again at the next check
            {
                logger.LogError(e, "The backup to {Folder} failed", _folder);
                _problem = "The last backup failed.";
            }
        } while (await timer.WaitForNextTickAsync(stop));
    }

    private async Task Make(CancellationToken stop)
    {
        var file = Path.Combine(_folder!, $"{Prefix}{time.GetLocalNow():yyyyMMdd-HHmmss}.bak");
        var unfinished = Path.Combine(_folder!, "unfinished.part"); // always the same one, so failures do not pile up
        await using (var connection = factory.Create())
            await connection.ExecuteAsync(new CommandDefinition(
                "DECLARE @db SYSNAME = DB_NAME(); BACKUP DATABASE @db TO DISK = @unfinished WITH INIT, CHECKSUM",
                new { unfinished }, commandTimeout: 600, cancellationToken: stop));
        File.Move(unfinished, file);
        Tidy(_folder!);
    }

    private void Copy()
    {
        if (string.IsNullOrEmpty(_copyTo) || Newest() is not { } newest) return;
        try
        {
            var target = Path.Combine(_copyTo, newest.Name);
            if (File.Exists(target)) return;
            File.Copy(newest.FullName, target + ".part", overwrite: true);
            File.Move(target + ".part", target);
            Tidy(_copyTo);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "The backup could not be copied to {Folder}", _copyTo);
            _problem = "The second copy of the backup could not be saved. Is the drive connected?";
        }
    }

    private FileInfo? Newest() => Directory.Exists(_folder)
        ? new DirectoryInfo(_folder).EnumerateFiles(Pattern).MaxBy(f => f.LastWriteTimeUtc) : null;

    private void Tidy(string folder)
    {
        var files = new DirectoryInfo(folder).GetFiles(Pattern);
        foreach (var name in NoLongerNeeded(files.Select(f => f.Name), DateOnly.FromDateTime(time.GetLocalNow().DateTime)))
            File.Delete(Path.Combine(folder, name));
    }

    /// <summary>Keeps every backup of today and yesterday, and the last one of each day before that.</summary>
    public static IEnumerable<string> NoLongerNeeded(IEnumerable<string> names, DateOnly today) =>
        from name in names
        where name.StartsWith(Prefix) && name.Length == Prefix.Length + "yyyyMMdd-HHmmss.bak".Length
        let day = DateOnly.TryParseExact(name.AsSpan(Prefix.Length, 8), "yyyyMMdd", out var d) ? d : (DateOnly?)null
        where day is not null
        group name by day.Value into sameDay
        from old in sameDay.Order().SkipLast(sameDay.Key >= today.AddDays(-1) ? sameDay.Count() : sameDay.Key >= today.AddDays(-KeepDays) ? 1 : 0)
        select old;
}
