using System.Linq.Expressions;
using Crm.Application.Abstractions.Services;
using Hangfire;

namespace Crm.Infrastructure.Jobs;

/// <summary>
/// Background job queue backed by Hangfire + PostgreSQL: jobs are persisted, retried
/// with exponential back-off, and processed by any number of worker instances.
/// </summary>
internal sealed class HangfireJobScheduler(IBackgroundJobClient client) : IJobScheduler
{
    public string Enqueue<TJob>(Expression<Func<TJob, Task>> job) => client.Enqueue(job);
}
