using Crm.Domain.Companies;
using Crm.Domain.Contacts;
using Crm.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Crm.Infrastructure.Persistence.Configurations;

internal sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ConfigureAuditable();
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.Domain).HasMaxLength(255);
        builder.Property(c => c.Industry).HasMaxLength(100);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Website).HasMaxLength(255);
        builder.Property(c => c.LogoUrl).HasMaxLength(1000);
        builder.Property(c => c.AnnualRevenue).HasPrecision(18, 2);
        builder.Property(c => c.Tags).HasColumnType("text[]");

        // Value object stored as columns of the same row (address_city, ...): no join needed.
        builder.OwnsOne(c => c.Address, a =>
        {
            a.Property(p => p.Street).HasMaxLength(200);
            a.Property(p => p.City).HasMaxLength(100);
            a.Property(p => p.State).HasMaxLength(100);
            a.Property(p => p.PostalCode).HasMaxLength(20);
            a.Property(p => p.Country).HasMaxLength(100);
        });

        builder.HasIndex(c => c.Domain).IsUnique().HasFilter("domain IS NOT NULL AND " + ConfigurationExtensions.NotDeleted);
        builder.HasIndex(c => c.Name);
        builder.HasTrigramIndex(c => c.Name);
        builder.HasTrigramIndex(c => c.Domain);
        builder.HasIndex(c => c.Tags).HasMethod("gin");
        builder.HasIndex(c => new { c.OwnerId, c.CreatedAtUtc });
        builder.HasIndex(c => c.Industry);

        builder.HasOne<User>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.ConfigureAuditable();
        builder.Ignore(c => c.FullName);
        builder.Property(c => c.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.JobTitle).HasMaxLength(150);
        builder.Property(c => c.AvatarUrl).HasMaxLength(1000);
        builder.Property(c => c.Source).HasConversion<short>();
        builder.Property(c => c.Tags).HasColumnType("text[]");

        builder.HasIndex(c => c.Email).IsUnique().HasFilter("email IS NOT NULL AND " + ConfigurationExtensions.NotDeleted);
        builder.HasIndex(c => new { c.LastName, c.FirstName }); // default sort of the grid
        builder.HasIndex(c => c.CompanyId);
        builder.HasIndex(c => new { c.OwnerId, c.CreatedAtUtc });
        builder.HasTrigramIndex(c => c.Email);
        builder.HasTrigramIndex(c => c.Phone);
        builder.HasIndex(c => c.Tags).HasMethod("gin");
        // + expression trigram index on (first_name || ' ' || last_name) — see SqlIndexes.

        builder.HasOne(c => c.Company).WithMany(co => co.Contacts).HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<User>().WithMany().HasForeignKey(c => c.OwnerId).OnDelete(DeleteBehavior.Restrict);
    }
}
