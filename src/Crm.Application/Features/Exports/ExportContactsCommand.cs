using Crm.Application.Abstractions.Messaging;

namespace Crm.Application.Features.Exports;

/// <summary>
/// Exporting 500k contacts can take minutes → the request only QUEUES the job and returns 202.
/// When the CSV is ready the user gets a real-time notification with the download link.
/// </summary>
public sealed record ExportContactsCommand(Guid? OwnerId, Guid? CompanyId, string? Tag) : ICommand<string>;

/// <summary>Bulk CSV import, processed in batches by the background worker.</summary>
public sealed record ImportContactsCommand(Stream Csv, string FileName) : ICommand<string>;
