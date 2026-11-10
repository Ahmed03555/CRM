using Crm.Api.Infrastructure;
using Crm.Application.Features.Auth.Login;
using Crm.Application.Features.Auth.Logout;
using Crm.Application.Features.Auth.Refresh;
using Crm.Application.Features.Users.ChangePassword;
using Crm.Application.Features.Users.GetCurrentUser;
using MediatR;

namespace Crm.Api.Endpoints;

internal sealed class AuthEndpoints : IEndpointGroup
{
    public void Map(IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Auth");

        auth.MapPost("/login", async (LoginCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToHttp())
            .AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Auth);

        auth.MapPost("/refresh", async (RefreshTokenCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToHttp())
            .AllowAnonymous().RequireRateLimiting(RateLimitPolicies.Auth);

        auth.MapPost("/logout", async (LogoutCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToHttp());

        auth.MapGet("/me", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetCurrentUserQuery(), ct)).ToHttp());

        auth.MapPost("/change-password", async (ChangePasswordCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToHttp());
    }
}
