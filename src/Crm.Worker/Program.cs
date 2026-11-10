using Crm.Application;
using Crm.Infrastructure;
using Crm.Infrastructure.Observability;
using Crm.Worker;
using Hangfire;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.AddCrmObservability("crm-worker");

// Hangfire server: N parallel workers per instance, critical queue first.
builder.Services.AddHangfireServer(o =>
{
    o.WorkerCount = builder.Configuration.GetValue("Jobs:WorkerCount", Environment.ProcessorCount * 4);
    o.Queues = ["critical", "default"];
    o.ServerName = $"crm-worker:{Environment.MachineName}";
});

builder.Services.AddHostedService<OutboxProcessor>();
builder.Services.AddHostedService<RecurringJobsRegistrar>();

var host = builder.Build();
await host.RunAsync();
