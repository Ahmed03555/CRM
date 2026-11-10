using Crm.Application.Abstractions.Data;
using Crm.Application.Abstractions.Messaging;
using Crm.Domain.Common;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Deals;
using Crm.Domain.Leads;
using Crm.Domain.Pipelines;
using Microsoft.EntityFrameworkCore;

namespace Crm.Application.Features.Leads.ConvertLead;

internal sealed class ConvertLeadCommandHandler(IApplicationDbContext db, TimeProvider timeProvider)
    : ICommandHandler<ConvertLeadCommand, ConvertLeadResult>
{
    public async Task<Result<ConvertLeadResult>> Handle(ConvertLeadCommand request, CancellationToken cancellationToken)
    {
        var lead = await db.Leads.SingleOrDefaultAsync(l => l.Id == request.LeadId, cancellationToken);
        if (lead is null)
        {
            return LeadErrors.NotFound(request.LeadId);
        }

        if (!string.IsNullOrEmpty(lead.Email) && await db.Contacts.AnyAsync(c => c.Email == lead.Email, cancellationToken))
        {
            return ContactErrors.EmailTaken;
        }

        var companyId = await ResolveCompanyAsync(lead, request.CreateCompany, cancellationToken);

        var contact = Contact.Create(lead.FirstName, lead.LastName, lead.Email, lead.Phone, lead.JobTitle,
            companyId, lead.OwnerId, lead.Source, tags: null);
        db.Contacts.Add(contact);

        Deal? deal = null;
        if (request.CreateDeal)
        {
            // Only the first open stage of the default pipeline is needed → tiny indexed query.
            var firstStage = await db.PipelineStages
                .Where(s => s.Type == StageType.Open && db.Pipelines.Any(p => p.Id == s.PipelineId && p.IsDefault))
                .OrderBy(s => s.Order)
                .FirstOrDefaultAsync(cancellationToken);

            if (firstStage is null)
            {
                return PipelineErrors.NoDefault;
            }

            deal = Deal.Create(request.DealTitle ?? $"{lead.CompanyName ?? $"{lead.FirstName} {lead.LastName}"} deal",
                request.DealAmount ?? 0, request.Currency, firstStage, companyId, contact.Id, lead.OwnerId,
                expectedCloseDate: null, tags: null);
            db.Deals.Add(deal);
        }

        var converted = lead.Convert(contact.Id, deal?.Id, timeProvider.GetUtcNow().UtcDateTime);
        if (converted.IsFailure)
        {
            return converted.Error;
        }

        // A single SaveChanges = a single transaction for contact + company + deal + lead.
        await db.SaveChangesAsync(cancellationToken);
        return new ConvertLeadResult(contact.Id, companyId, deal?.Id);
    }

    private async Task<Guid?> ResolveCompanyAsync(Lead lead, bool createCompany, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(lead.CompanyName))
        {
            return null;
        }

        // Re-use an existing account with the same name instead of creating a duplicate.
        var existingId = await db.Companies
            .Where(c => c.Name == lead.CompanyName)
            .Select(c => (Guid?)c.Id)
            .FirstOrDefaultAsync(ct);

        if (existingId is not null || !createCompany)
        {
            return existingId;
        }

        var company = Company.Create(lead.CompanyName, domain: null, industry: null, employeeCount: null,
            annualRevenue: null, phone: null, website: null, address: null, lead.OwnerId, tags: null);
        db.Companies.Add(company);
        return company.Id;
    }
}
