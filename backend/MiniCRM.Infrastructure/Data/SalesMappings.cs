using Microsoft.EntityFrameworkCore;
using MiniCRM.Domain;

namespace MiniCRM.Infrastructure.Data;

public static class SalesMappings
{
    public static void ConfigureSales(this ModelBuilder model)
    {
        var contacts = model.Entity<Contact>();
        contacts.HasAlternateKey(c => new { c.WorkspaceId, c.Id });
        contacts.HasOne<Workspace>().WithMany().HasForeignKey(c => c.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        contacts.Property(c => c.Version).IsConcurrencyToken();
        contacts.Property(c => c.Name).HasMaxLength(200);
        contacts.Property(c => c.Phone).HasMaxLength(50);
        contacts.Property(c => c.PhoneDigits).HasMaxLength(50);
        contacts.Property(c => c.Email).HasMaxLength(254);
        contacts.Property<string>("NormalizedName").HasComputedColumnSql("lower(\"Name\")", stored: true);
        contacts.HasIndex(nameof(Contact.WorkspaceId), "NormalizedName", nameof(Contact.Id));
        contacts.HasIndex(c => new { c.WorkspaceId, c.PhoneDigits });
        contacts.ToTable(t => t.HasCheckConstraint("CK_Contact_Name", "btrim(\"Name\") <> ''"));

        var notes = model.Entity<Note>();
        notes.HasAlternateKey(n => new { n.WorkspaceId, n.Id });
        notes.HasOne<Contact>().WithMany()
            .HasForeignKey(n => new { n.WorkspaceId, n.ContactId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id }).OnDelete(DeleteBehavior.Restrict);
        notes.HasOne<Membership>().WithMany()
            .HasForeignKey(n => new { n.WorkspaceId, n.AuthorId }).OnDelete(DeleteBehavior.Restrict);
        notes.Property(n => n.Text).HasMaxLength(4000);
        notes.HasIndex(n => new { n.WorkspaceId, n.ContactId, n.CreatedAt, n.Id });
        notes.ToTable(t => t.HasCheckConstraint("CK_Note_Text", "btrim(\"Text\") <> ''"));

        var stages = model.Entity<Stage>();
        stages.HasAlternateKey(s => new { s.WorkspaceId, s.Id });
        stages.HasOne<Workspace>().WithMany().HasForeignKey(s => s.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        stages.HasIndex(s => new { s.WorkspaceId, s.Key }).IsUnique();
        stages.HasIndex(s => new { s.WorkspaceId, s.SortOrder }).IsUnique();
        stages.ToTable(t => t.HasCheckConstraint("CK_Stage_Outcome", """
            ("Key" IN ('new','contacted','negotiation') AND "Outcome" = 'open')
            OR ("Key" IN ('won','lost') AND "Outcome" = "Key")
            """));

        var deals = model.Entity<Deal>();
        deals.HasAlternateKey(d => new { d.WorkspaceId, d.Id });
        deals.HasOne<Contact>().WithMany()
            .HasForeignKey(d => new { d.WorkspaceId, d.ContactId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id }).OnDelete(DeleteBehavior.Restrict);
        deals.HasOne<Stage>().WithMany()
            .HasForeignKey(d => new { d.WorkspaceId, d.StageId })
            .HasPrincipalKey(s => new { s.WorkspaceId, s.Id }).OnDelete(DeleteBehavior.Restrict);
        deals.HasOne<Membership>().WithMany()
            .HasForeignKey(d => new { d.WorkspaceId, d.AssigneeId }).OnDelete(DeleteBehavior.Restrict);
        deals.Property(d => d.Version).IsConcurrencyToken();
        deals.Property(d => d.Title).HasMaxLength(200);
        deals.Property(d => d.Value).HasPrecision(18, 2);
        deals.Property(d => d.LossReason).HasMaxLength(500);
        deals.HasIndex(d => new { d.WorkspaceId, d.StageId, d.UpdatedAt, d.Id });
        deals.HasIndex(d => new { d.WorkspaceId, d.ChatId }).IsUnique()
            .HasFilter("\"ChatId\" IS NOT NULL AND \"ClosedAt\" IS NULL");
        deals.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Deal_Title", "btrim(\"Title\") <> ''");
            t.HasCheckConstraint("CK_Deal_Value", "\"Value\" BETWEEN 0 AND 9999999999999999.99");
            t.HasCheckConstraint("CK_Deal_Source", """
                ("Source" = 'manual' AND "ChatId" IS NULL)
                OR ("Source" = 'telegram' AND "ChatId" IS NOT NULL)
                """);
        });

        var tasks = model.Entity<FollowUpTask>();
        tasks.HasAlternateKey(f => new { f.WorkspaceId, f.Id });
        tasks.HasOne<Workspace>().WithMany().HasForeignKey(f => f.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne<Deal>().WithMany()
            .HasForeignKey(f => new { f.WorkspaceId, f.DealId })
            .HasPrincipalKey(d => new { d.WorkspaceId, d.Id }).OnDelete(DeleteBehavior.Restrict);
        tasks.HasOne<Membership>().WithMany()
            .HasForeignKey(f => new { f.WorkspaceId, f.AssigneeId }).OnDelete(DeleteBehavior.Restrict);
        tasks.Property(f => f.Version).IsConcurrencyToken();
        tasks.Property(f => f.Title).HasMaxLength(200);
        const string pending = "\"CompletedAt\" IS NULL AND \"CancelledAt\" IS NULL";
        tasks.HasIndex(f => new { f.WorkspaceId, f.DueAt, f.Id }).HasFilter(pending);
        tasks.HasIndex(f => new { f.WorkspaceId, f.DealId, f.DueAt, f.Id }).HasFilter(pending);
        tasks.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Task_Title", "btrim(\"Title\") <> ''");
            t.HasCheckConstraint("CK_Task_Outcome", "\"CompletedAt\" IS NULL OR \"CancelledAt\" IS NULL");
        });
    }
}
