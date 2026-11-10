using Crm.Application.Abstractions.Caching;
using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Services;
using Crm.Infrastructure.Caching;
using Crm.Infrastructure.Identity;
using Crm.Infrastructure.Jobs;
using Crm.Infrastructure.Messaging;
using Crm.Infrastructure.Persistence;
using Crm.Infrastructure.Persistence.Interceptors;
using Crm.Infrastructure.Persistence.Outbox;
using Crm.Infrastructure.Realtime;
using Crm.Infrastructure.Storage;
using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Npgsql;
using Polly;
using StackExchange.Redis;

namespace Crm.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();

        services.AddPersistence(configuration);
        var redis = services.AddRedis(configuration);
        services.AddCaching(redis);
        services.AddBackgroundJobs(configuration);
        services.AddIdentityServices(configuration);
        services.AddExternalServices(configuration);
        services.AddRealtime(redis);
        services.AddCrmHealthChecks(configuration);

        return services;
    }

    private static void AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var writeConnection = BuildConnectionString(configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("ConnectionStrings:Database is missing."));
        // Reads can be served by a streaming replica; falls back to the primary when not configured.
        var replica = configuration.GetConnectionString("ReadReplica");
        var readConnection = string.IsNullOrWhiteSpace(replica) ? writeConnection : BuildConnectionString(replica);

        services.AddSingleton<AuditingInterceptor>();
        services.AddSingleton<OutboxInterceptor>();
        services.AddSingleton<SlowQueryInterceptor>();

        // DbContext POOLING: contexts are reset and reused instead of allocated per request.
        services.AddDbContextPool<ApplicationDbContext>((sp, options) =>
        {
            options.UseNpgsql(writeConnection, npgsql => npgsql
                    .EnableRetryOnFailure(maxRetryCount: 3)          // transient network blips
                    .CommandTimeout(30)
                    .MigrationsHistoryTable("__ef_migrations_history"))
                .ConfigureWarnings(IgnoreIntentionalWarnings)
                .AddInterceptors(
                    sp.GetRequiredService<AuditingInterceptor>(),
                    sp.GetRequiredService<OutboxInterceptor>(),
                    sp.GetRequiredService<SlowQueryInterceptor>());
        }, poolSize: 512);

        services.AddPooledDbContextFactory<ReadDbContext>((sp, options) =>
        {
            options.UseNpgsql(readConnection, npgsql => npgsql.EnableRetryOnFailure(3).CommandTimeout(30))
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking)
                .ConfigureWarnings(IgnoreIntentionalWarnings)
                .AddInterceptors(sp.GetRequiredService<SlowQueryInterceptor>());
        }, poolSize: 512);

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<ApplicationDbContext>());
        services.AddSingleton<IReadDbContextFactory, ReadDbContextFactory>();
        services.AddScoped<IReadDbContext>(sp => sp.GetRequiredService<IDbContextFactory<ReadDbContext>>().CreateDbContext());
        services.AddScoped<ProcessOutboxJob>();
    }

    /// <summary>
    /// Company.Address is an OPTIONAL value object stored in the company row: when every address
    /// column is NULL there simply is no address — exactly the behaviour EF warns about, so the
    /// warning is silenced on purpose.
    /// </summary>
    private static void IgnoreIntentionalWarnings(Microsoft.EntityFrameworkCore.Diagnostics.WarningsConfigurationBuilder warnings) =>
        warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.OptionalDependentWithoutIdentifyingPropertyWarning);

    /// <summary>
    /// Npgsql CONNECTION POOLING: physical connections are kept open and reused.
    /// Sizes are tuned per instance (N instances × MaxPoolSize must stay under max_connections,
    /// or put PgBouncer in front for very large fleets).
    /// </summary>
    private static string BuildConnectionString(string raw) => new NpgsqlConnectionStringBuilder(raw)
    {
        Pooling = true,
        MinPoolSize = 5,
        MaxPoolSize = 100,
        ConnectionIdleLifetime = 300,
        NoResetOnClose = true,     // skip DISCARD ALL on return to the pool (faster)
        MaxAutoPrepare = 100,      // server-side prepared statements for hot queries
        AutoPrepareMinUsages = 2
    }.ConnectionString;

    /// <summary>
    /// Shared multiplexer for data-protection keys. The cache and the SignalR backplane each own
    /// their OWN connection (they dispose it on shutdown, so it must not be shared).
    /// </summary>
    private static ConfigurationOptions? AddRedis(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        var options = ConfigurationOptions.Parse(connectionString);
        options.AbortOnConnectFail = false;  // start even if Redis is briefly down; cache degrades to L1
        options.ConnectTimeout = 3_000;
        options.SyncTimeout = 1_000;
        var multiplexer = ConnectionMultiplexer.Connect(options);
        services.AddSingleton<IConnectionMultiplexer>(multiplexer);

        // Shared data-protection keys → cookies/tokens issued by one instance are valid on all.
        services.AddDataProtection().SetApplicationName("crm").PersistKeysToStackExchangeRedis(multiplexer, "crm:dataprotection-keys");
        return options;
    }

    private static void AddCaching(this IServiceCollection services, ConfigurationOptions? redis)
    {
        if (redis is not null)
        {
            // L2 for HybridCache: shared by all instances behind the load balancer.
            services.AddStackExchangeRedisCache(o =>
            {
                o.ConfigurationOptions = redis.Clone();
                o.InstanceName = "crm:";
            });
        }

        services.AddHybridCache(o =>
        {
            o.MaximumPayloadBytes = 4 * 1024 * 1024;
            o.DefaultEntryOptions = new Microsoft.Extensions.Caching.Hybrid.HybridCacheEntryOptions
            {
                Expiration = TimeSpan.FromMinutes(5),
                LocalCacheExpiration = TimeSpan.FromSeconds(30)
            };
        });
        services.AddSingleton<ICacheService, HybridCacheService>();
    }

    private static void AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Database")!;
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connection), new PostgreSqlStorageOptions
            {
                SchemaName = "hangfire",
                QueuePollInterval = TimeSpan.FromSeconds(1),
                PrepareSchemaIfNecessary = true
            }));
        services.AddSingleton<IJobScheduler, HangfireJobScheduler>();
    }

    private static void AddIdentityServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ICurrentUser, CurrentUser>();
    }

    private static void AddExternalServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.Section));
        services.Configure<AppOptions>(configuration.GetSection(AppOptions.Section));

        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IImageProcessor, MagickImageProcessor>();
        services.AddSingleton<ILinkBuilder, LinkBuilder>();

        if (string.IsNullOrWhiteSpace(configuration[$"{SmtpOptions.Section}:Host"]))
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        else
            services.AddSingleton<IEmailSender, SmtpEmailSender>();

        // Every EXTERNAL HTTP call gets a timeout per attempt, a total timeout, retries with
        // jittered back-off and a circuit breaker — a slow third party can never pile up threads.
        services.AddHttpClient<IWebhookSender, WebhookSender>()
            .AddResilienceHandler("webhooks", pipeline =>
            {
                pipeline.AddTimeout(TimeSpan.FromSeconds(15));                         // total
                pipeline.AddRetry(new HttpRetryStrategyOptions { MaxRetryAttempts = 2, UseJitter = true });
                pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions { SamplingDuration = TimeSpan.FromSeconds(30) });
                pipeline.AddTimeout(TimeSpan.FromSeconds(5));                          // per attempt
            });
    }

    private static void AddRealtime(this IServiceCollection services, ConfigurationOptions? redis)
    {
        var signalR = services.AddSignalR(o => o.EnableDetailedErrors = false);
        if (redis is not null)
        {
            // Redis backplane: a message sent on any instance (or the worker) reaches every socket.
            signalR.AddStackExchangeRedis(o =>
            {
                o.Configuration = redis.Clone();
                o.Configuration.ChannelPrefix = RedisChannel.Literal("crm");
            });
        }

        services.AddSingleton<IUserIdProvider, SubClaimUserIdProvider>();
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
    }

    private static void AddCrmHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        var checks = services.AddHealthChecks()
            .AddNpgSql(configuration.GetConnectionString("Database")!, name: "postgres", tags: ["ready"]);

        if (!string.IsNullOrWhiteSpace(configuration.GetConnectionString("Redis")))
        {
            checks.AddRedis(configuration.GetConnectionString("Redis")!, name: "redis", tags: ["ready"]);
        }
    }
}
