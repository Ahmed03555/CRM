using System.Globalization;
using System.Text;
using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Application.Common;
using Crm.Application.Common.Notifications;
using Crm.Domain.Common;
using Crm.Domain.Contacts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Crm.Application.Jobs;

/// <summary>
/// CSV export / import of contacts, executed by the background worker.
/// Both stream in batches so memory stays flat for millions of rows.
/// </summary>
public sealed class ContactCsvJobs(
    IReadDbContextFactory readFactory,
    IServiceScopeFactory scopeFactory,
    IFileStorage storage,
    ICacheService cache,
    NotificationDispatcher notifier)
{
    private const int BatchSize = 1_000;
    private static readonly string[] Header = ["FirstName", "LastName", "Email", "Phone", "JobTitle", "Tags"];

    public async Task ExportAsync(Guid requestedBy, Guid? ownerId, Guid? companyId, string? tag, CancellationToken cancellationToken)
    {
        await using var db = readFactory.Create();
        var tagFilter = tag?.Trim().ToLowerInvariant();

        var rows = db.Contacts
            .WhereIf(ownerId.HasValue, c => c.OwnerId == ownerId)
            .WhereIf(companyId.HasValue, c => c.CompanyId == companyId)
            .WhereIf(!string.IsNullOrEmpty(tagFilter), c => c.Tags.Contains(tagFilter!))
            .OrderBy(c => c.Id)
            .Select(c => new { c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle, c.Tags })
            .AsAsyncEnumerable(); // streamed row by row — never the whole table in memory

        await using var buffer = new MemoryStream();
        await using (var writer = new StreamWriter(buffer, new UTF8Encoding(true), leaveOpen: true))
        {
            await writer.WriteLineAsync(string.Join(',', Header));
            await foreach (var c in rows.WithCancellation(cancellationToken))
            {
                await writer.WriteLineAsync(Csv.Line(c.FirstName, c.LastName, c.Email, c.Phone, c.JobTitle, string.Join('|', c.Tags)));
            }
        }

        buffer.Position = 0;
        var file = await storage.SaveAsync(buffer, $"contacts-{DateTime.UtcNow:yyyyMMddHHmmss}.csv", "exports", cancellationToken);
        await notifier.NotifyAsync(requestedBy, "Export ready", "Your contacts export is ready to download.", file.Url,
            cancellationToken: cancellationToken);
    }

    public async Task ImportAsync(Guid requestedBy, string storagePath, CancellationToken cancellationToken)
    {
        await using var stream = await storage.OpenReadAsync(storagePath, cancellationToken);
        using var reader = new StreamReader(stream);

        var header = Csv.Parse(await reader.ReadLineAsync(cancellationToken) ?? string.Empty);
        int Col(string name) => header.FindIndex(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
        int first = Col("FirstName"), last = Col("LastName"), email = Col("Email"), phone = Col("Phone"), title = Col("JobTitle"), tags = Col("Tags");

        var imported = 0;
        var skipped = 0;
        var batch = new List<Contact>(BatchSize);

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            var f = Csv.Parse(line);
            string? Get(int i) => i >= 0 && i < f.Count && f[i].Length > 0 ? f[i] : null;

            if (Get(first) is not { } firstName || Get(last) is not { } lastName)
            {
                skipped++;
                continue;
            }

            batch.Add(Contact.Create(firstName, lastName, Get(email), Get(phone), Get(title), null, requestedBy,
                LeadSource.Unknown, Get(tags)?.Split('|')));

            if (batch.Count == BatchSize)
            {
                (var ok, var dup) = await SaveBatchAsync(batch, cancellationToken);
                imported += ok;
                skipped += dup;
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            (var ok, var dup) = await SaveBatchAsync(batch, cancellationToken);
            imported += ok;
            skipped += dup;
        }

        await cache.RemoveByTagsAsync([CacheTag.Contacts, CacheTag.Search, CacheTag.Dashboard], cancellationToken);
        await notifier.NotifyAsync(requestedBy, "Import finished",
            $"{imported.ToString(CultureInfo.InvariantCulture)} contacts imported, {skipped.ToString(CultureInfo.InvariantCulture)} skipped.",
            "/contacts", cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Each batch uses a FRESH scope/DbContext so the change tracker never grows,
    /// and duplicate e-mails are filtered with ONE "IN (...)" query per batch (not one per row).
    /// </summary>
    private async Task<(int Imported, int Skipped)> SaveBatchAsync(List<Contact> batch, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();

        var emails = batch.Where(c => c.Email != null).Select(c => c.Email!).Distinct().ToList();
        var existing = await db.Contacts.Where(c => c.Email != null && emails.Contains(c.Email)).Select(c => c.Email!).ToListAsync(ct);
        var taken = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

        var fresh = batch.Where(c => c.Email is null || taken.Add(c.Email)).ToList();
        db.Contacts.AddRange(fresh);
        await db.SaveChangesAsync(ct);

        return (fresh.Count, batch.Count - fresh.Count);
    }
}

/// <summary>Minimal RFC-4180 CSV helpers (quotes, escaped quotes, commas inside quotes).</summary>
internal static class Csv
{
    public static string Line(params string?[] values) => string.Join(',', values.Select(Escape));

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        // Neutralise spreadsheet formula injection (=, +, -, @ at the start of a cell).
        if ("=+-@".Contains(value[0])) value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    public static List<string> Parse(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (inQuotes)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (ch == '"') inQuotes = false;
                else current.Append(ch);
            }
            else if (ch == '"') inQuotes = true;
            else if (ch == ',') { fields.Add(current.ToString().Trim()); current.Clear(); }
            else current.Append(ch);
        }

        fields.Add(current.ToString().Trim());
        return fields;
    }
}
