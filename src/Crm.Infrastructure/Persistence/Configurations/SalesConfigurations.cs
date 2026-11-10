using Crm.Domain.Campaigns;
using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Deals;
using Crm.Domain.Leads;
using Crm.Domain.Pipelines;
using Crm.Domain.Products;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

internal sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(l => l.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(l => l.LastName).HasMaxLength(100).IsRequired();
        builder.Property(l => l.Email).HasMaxLength(256);
        builder.Property(l => l.Phone).HasMaxLength(50);
        builder.Property(l => l.CompanyName).HasMaxLength(200);
        builder.Property(l => l.JobTitle).HasMaxLength(150);
        builder.Property(l => l.Notes).HasMaxLength(4000);
        builder.Property(l => l.Source).HasConversion<short>();
        builder.Property(l => l.Status).HasConversion<short>();

        builder.HasIndex(l => new { l.Status, l.Score });            // "hot leads" view
        builder.HasIndex(l => new { l.OwnerId, l.CreatedAtUtc });
        builder.HasIndex(l => l.CampaignId);
        builder.HasIndex(l => l.Source);
        builder.HasTrigramIndex(l => l.Email);
        builder.HasTrigramIndex(l => l.CompanyName);

        builder.HasOne<User>().WithMany().HasForeignKey(l => l.OwnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(l => l.CampaignId).OnDelete(DeleteBehavior.SetNull);
    }
}

internal sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(4000);
        builder.Property(c => c.Type).HasConversion<short>();
        builder.Property(c => c.Status).HasConversion<short>();
        builder.Property(c => c.Budget).HasPrecision(18, 2);
        builder.Property(c => c.ActualCost).HasPrecision(18, 2);
        builder.Property(c => c.ExpectedRevenue).HasPrecision(18, 2);
        builder.HasIndex(c => new { c.Status, c.StartDate });
    }
}

internal sealed class PipelineConfiguration : IEntityTypeConfiguration<Pipeline>
{
    public void Configure(EntityTypeBuilder<Pipeline> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(p => p.Name).HasMaxLength(100).IsRequired();
        builder.HasMany(p => p.Stages).WithOne().HasForeignKey(s => s.PipelineId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(p => p.Stages).UsePropertyAccessMode(PropertyAccessMode.Field);
        // At most one default pipeline (partial unique index).
        builder.HasIndex(p => p.IsDefault).IsUnique().HasFilter("is_default = true AND " + ConfigurationExtensions.NotDeleted);
    }
}

internal sealed class PipelineStageConfiguration : IEntityTypeConfiguration<PipelineStage>
{
    public void Configure(EntityTypeBuilder<PipelineStage> builder)
    {
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Ignore(s => s.DomainEvents);
        builder.Property(s => s.Name).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Type).HasConversion<short>();
        builder.HasIndex(s => new { s.PipelineId, s.Order }).IsUnique();
    }
}

internal sealed class DealConfiguration : IEntityTypeConfiguration<Deal>
{
    public void Configure(EntityTypeBuilder<Deal> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(d => d.Title).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Amount).HasPrecision(18, 2);
        builder.Property(d => d.Currency).HasMaxLength(3).IsFixedLength();
        builder.Property(d => d.LostReason).HasMaxLength(500);
        builder.Property(d => d.Status).HasConversion<short>();
        builder.Property(d => d.Tags).HasColumnType("text[]");

        builder.HasOne(d => d.Stage).WithMany().HasForeignKey(d => d.StageId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Pipeline>().WithMany().HasForeignKey(d => d.PipelineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Company>().WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Contact>().WithMany().HasForeignKey(d => d.ContactId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(d => d.OwnerId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(d => d.LineItems).WithOne().HasForeignKey(i => i.DealId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(d => d.LineItems).UsePropertyAccessMode(PropertyAccessMode.Field);

        // Kanban column = (stage) ordered by amount → covered by one composite index.
        builder.HasIndex(d => new { d.StageId, d.Amount });
        builder.HasIndex(d => new { d.PipelineId, d.Status });
        builder.HasIndex(d => new { d.OwnerId, d.Status });
        builder.HasIndex(d => new { d.Status, d.ClosedAtUtc });  // revenue charts / win rate
        builder.HasIndex(d => d.ExpectedCloseDate);
        builder.HasIndex(d => d.CompanyId);
        builder.HasIndex(d => d.ContactId);
        builder.HasTrigramIndex(d => d.Title);
        builder.HasIndex(d => d.Tags).HasMethod("gin");
    }
}

internal sealed class DealLineItemConfiguration : IEntityTypeConfiguration<DealLineItem>
{
    public void Configure(EntityTypeBuilder<DealLineItem> builder)
    {
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Ignore(i => i.DomainEvents);
        builder.Ignore(i => i.Total);
        builder.Property(i => i.ProductName).HasMaxLength(200).IsRequired();
        builder.Property(i => i.UnitPrice).HasPrecision(18, 2);
        builder.Property(i => i.DiscountPercent).HasPrecision(5, 2);
        builder.HasIndex(i => i.DealId);
        builder.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.Sku).HasMaxLength(64).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.UnitPrice).HasPrecision(18, 2);
        builder.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
        builder.HasIndex(p => p.Sku).IsUnique().HasFilter(ConfigurationExtensions.NotDeleted);
        builder.HasTrigramIndex(p => p.Name);
    }
}
