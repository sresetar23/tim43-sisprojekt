using EvidencePortal.Api.Models;
using EvidencePortal.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace EvidencePortal.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, CurrentCompany currentCompany) : DbContext(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Obligation> Obligations => Set<Obligation>();
    public DbSet<EvidenceSuggestion> EvidenceSuggestions => Set<EvidenceSuggestion>();
    public DbSet<EvidenceType> EvidenceTypes => Set<EvidenceType>();
    public DbSet<Evidence> Evidence => Set<Evidence>();
    public DbSet<AiAnalysis> AiAnalyses => Set<AiAnalysis>();

    private int? CompanyId => currentCompany.Id;

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Company>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Oib).HasMaxLength(11).IsRequired();
            e.HasIndex(x => x.Oib).IsUnique();
            e.Property(x => x.PasswordHash).IsRequired();
            e.Property(x => x.CreatedUtc).HasConversion(ToUtc, FromUtc);
        });

        b.Entity<Category>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(10).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<Obligation>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Code);
            e.Property(x => x.Name).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.Category).WithMany(k => k.Obligations)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<EvidenceSuggestion>(e =>
        {
            e.Property(x => x.Text).HasMaxLength(500).IsRequired();
            e.HasOne(x => x.Obligation).WithMany(o => o.EvidenceSuggestions)
                .HasForeignKey(x => x.ObligationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EvidenceType>(e =>
        {
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Code).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.InputMode).HasConversion<string>().HasMaxLength(30);
        });

        b.Entity<Evidence>(e =>
        {
            e.ToTable("Evidence");
            e.Property(x => x.Name).HasMaxLength(300).IsRequired();
            e.Property(x => x.ResponsiblePerson).HasMaxLength(200).IsRequired();
            e.Property(x => x.Url).HasMaxLength(2000);
            e.Property(x => x.CreatedUtc).HasConversion(ToUtc, FromUtc);
            e.HasOne(x => x.Company).WithMany(c => c.Evidence)
                .HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Obligation).WithMany(o => o.Evidence)
                .HasForeignKey(x => x.ObligationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.EvidenceType).WithMany()
                .HasForeignKey(x => x.EvidenceTypeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.CompanyId, x.ObligationId });

            e.HasQueryFilter(x => x.CompanyId == CompanyId);
        });

        b.Entity<AiAnalysis>(e =>
        {
            e.HasOne(x => x.Evidence).WithOne(d => d.AiAnalysis)
                .HasForeignKey<AiAnalysis>(x => x.EvidenceId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.EvidenceId).IsUnique();
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.SuggestedCoverage).HasConversion<string>();
            e.Property(x => x.SelectedCoverage).HasConversion<string>();
            e.Property(x => x.CreatedUtc).HasConversion(ToUtc, FromUtc);

            e.HasQueryFilter(x => x.Evidence.CompanyId == CompanyId);
        });
    }

    private static readonly System.Linq.Expressions.Expression<Func<DateTime, DateTime>> ToUtc = v => v.ToUniversalTime();
    private static readonly System.Linq.Expressions.Expression<Func<DateTime, DateTime>> FromUtc = v => DateTime.SpecifyKind(v, DateTimeKind.Utc);
}
