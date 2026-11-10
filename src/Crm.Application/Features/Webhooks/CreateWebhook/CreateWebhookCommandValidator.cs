using Crm.Domain.Webhooks;
using FluentValidation;

namespace Crm.Application.Features.Webhooks.CreateWebhook;

internal sealed class CreateWebhookCommandValidator : AbstractValidator<CreateWebhookCommand>
{
    public CreateWebhookCommandValidator()
    {
        RuleFor(x => x.Url).NotEmpty().MaximumLength(2000)
            .Must(u => Uri.TryCreate(u, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .WithMessage("Webhook URL must be an absolute https URL.");
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Events).NotEmpty();
        RuleForEach(x => x.Events)
            .Must(e => e == WebhookSubscription.AllEvents || WebhookEvents.All.Contains(e))
            .WithMessage(e => $"Unknown event. Allowed: *, {string.Join(", ", WebhookEvents.All)}.");
    }
}
