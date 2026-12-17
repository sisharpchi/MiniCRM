using Microsoft.EntityFrameworkCore;
using MiniCRM.Domain;

namespace MiniCRM.Infrastructure.Data;

public static class ProviderMappings
{
    public static void ConfigureProviders(this ModelBuilder model)
    {
        var bots = model.Entity<TelegramConnection>();
        bots.HasAlternateKey(b => new { b.WorkspaceId, b.Id });
        bots.HasOne<Workspace>().WithMany().HasForeignKey(b => b.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        bots.HasIndex(b => b.WorkspaceId).IsUnique();
        bots.HasIndex(b => b.BotUserId).IsUnique();
        bots.Property(b => b.Version).IsConcurrencyToken();
        bots.ToTable(t => t.HasCheckConstraint("CK_Bot_State", """
            "State" IN ('connecting','active','disconnecting','disconnected','failed')
            AND ("State" <> 'active' OR ("ProtectedToken" IS NOT NULL AND "SecretDigest" IS NOT NULL))
            AND ("State" <> 'disconnected' OR ("ProtectedToken" IS NULL AND "SecretDigest" IS NULL))
            """));

        var chats = model.Entity<Chat>();
        chats.HasAlternateKey(c => new { c.WorkspaceId, c.Id });
        chats.HasIndex(c => new { c.ConnectionId, c.ExternalChatId }).IsUnique();
        chats.HasOne<TelegramConnection>().WithMany()
            .HasForeignKey(c => new { c.WorkspaceId, c.ConnectionId })
            .HasPrincipalKey(b => new { b.WorkspaceId, b.Id }).OnDelete(DeleteBehavior.Restrict);
        chats.HasOne<Contact>().WithMany()
            .HasForeignKey(c => new { c.WorkspaceId, c.ContactId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id }).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Deal>().HasOne<Chat>().WithMany()
            .HasForeignKey(d => new { d.WorkspaceId, d.ChatId, d.ContactId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id, c.ContactId }).OnDelete(DeleteBehavior.Restrict);

        var receipts = model.Entity<UpdateReceipt>();
        receipts.HasKey(r => new { r.ConnectionId, r.UpdateId });
        receipts.HasOne<TelegramConnection>().WithMany()
            .HasForeignKey(r => new { r.WorkspaceId, r.ConnectionId })
            .HasPrincipalKey(b => new { b.WorkspaceId, b.Id }).OnDelete(DeleteBehavior.Restrict);

        var messages = model.Entity<Message>();
        messages.HasAlternateKey(m => new { m.WorkspaceId, m.Id });
        messages.HasIndex(m => new { m.WorkspaceId, m.DealId, m.CreatedAt, m.Id });
        messages.HasIndex(m => new { m.WorkspaceId, m.RequestId }).IsUnique();
        messages.HasIndex(m => new { m.WorkspaceId, m.PreviewNonce }).IsUnique();
        messages.HasIndex(m => new { m.WorkspaceId, m.ChatId, m.ProviderMessageId }).IsUnique();
        messages.HasIndex(m => new { m.WorkspaceId, m.ConnectionId, m.UpdateId }).IsUnique();
        messages.HasOne<Deal>().WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.DealId })
            .HasPrincipalKey(d => new { d.WorkspaceId, d.Id }).OnDelete(DeleteBehavior.Restrict);
        messages.HasOne<Chat>().WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.ChatId, m.ConnectionId })
            .HasPrincipalKey(c => new { c.WorkspaceId, c.Id, c.ConnectionId }).OnDelete(DeleteBehavior.Restrict);
        messages.HasOne<UpdateReceipt>().WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.ConnectionId, m.UpdateId })
            .HasPrincipalKey(r => new { r.WorkspaceId, r.ConnectionId, r.UpdateId }).OnDelete(DeleteBehavior.Restrict);
        messages.HasOne<Membership>().WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.ActorId }).OnDelete(DeleteBehavior.Restrict);
        messages.HasOne<Membership>().WithMany()
            .HasForeignKey(m => new { m.WorkspaceId, m.AcknowledgedBy }).OnDelete(DeleteBehavior.Restrict);
        messages.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Message_Delivery", """
                ("Direction" = 'inbound' AND "State" = 'received' AND "UpdateId" IS NOT NULL
                 AND "ProviderMessageId" IS NOT NULL AND "RequestId" IS NULL AND "PreviewNonce" IS NULL
                 AND "ActorId" IS NULL AND "PayloadDigest" IS NULL AND "AcknowledgedAt" IS NULL)
                OR
                ("Direction" = 'outbound' AND "State" IN ('pending','accepted','failed','unknown')
                 AND "UpdateId" IS NULL AND "RequestId" IS NOT NULL AND "PreviewNonce" IS NOT NULL
                 AND "ActorId" IS NOT NULL AND "PayloadDigest" IS NOT NULL
                 AND ("State" = 'accepted') = ("ProviderMessageId" IS NOT NULL))
                """);
            t.HasCheckConstraint("CK_Message_Acknowledgment", """
                ("AcknowledgedAt" IS NULL) = ("AcknowledgedBy" IS NULL)
                """);
        });

        var usage = model.Entity<AiUsage>();
        usage.HasAlternateKey(u => new { u.WorkspaceId, u.Id });
        usage.HasIndex(u => new { u.WorkspaceId, u.Day }).IsUnique();
        usage.HasOne<Workspace>().WithMany().HasForeignKey(u => u.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        usage.ToTable(t => t.HasCheckConstraint("CK_AiUsage_Budget", """
            "Reserved" BETWEEN 0 AND 50 AND "InputTokens" >= 0 AND "OutputTokens" >= 0
            """));

        var reservations = model.Entity<AiCallReservation>();
        reservations.HasOne<Membership>().WithMany()
            .HasForeignKey(reservation => new { reservation.WorkspaceId, reservation.UserId })
            .OnDelete(DeleteBehavior.Restrict);
        reservations.HasIndex(reservation => new { reservation.WorkspaceId, reservation.UserId, reservation.ReservedAt });
    }
}
