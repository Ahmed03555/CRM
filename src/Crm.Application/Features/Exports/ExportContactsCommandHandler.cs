using Crm.Application.Abstractions.Messaging;
using Crm.Application.Abstractions.Services;
using Crm.Application.Jobs;
using Crm.Domain.Common;

namespace Crm.Application.Features.Exports;

internal sealed class ExportContactsCommandHandler(IJobScheduler jobs, ICurrentUser currentUser)
    : ICommandHandler<ExportContactsCommand, string>
{
    public Task<Result<string>> Handle(ExportContactsCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var jobId = jobs.Enqueue<ContactCsvJobs>(job =>
            job.ExportAsync(userId, request.OwnerId, request.CompanyId, request.Tag, CancellationToken.None));

        return Task.FromResult(Result.Success(jobId));
    }
}

internal sealed class ImportContactsCommandHandler(IJobScheduler jobs, IFileStorage storage, ICurrentUser currentUser)
    : ICommandHandler<ImportContactsCommand, string>
{
    public async Task<Result<string>> Handle(ImportContactsCommand request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        // Persist the upload first: the worker may run on another machine.
        var stored = await storage.SaveAsync(request.Csv, Path.GetFileName(request.FileName), "imports", cancellationToken);
        var path = stored.Path;
        return jobs.Enqueue<ContactCsvJobs>(job => job.ImportAsync(userId, path, CancellationToken.None));
    }
}
