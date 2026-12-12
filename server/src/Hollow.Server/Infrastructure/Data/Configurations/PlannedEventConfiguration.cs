using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class PlannedEventConfiguration : IEntityTypeConfiguration<PlannedEvent>
{
    public void Configure(EntityTypeBuilder<PlannedEvent> builder)
    {
        builder.HasKey(e => e.MessageId);
        builder.HasOne(e => e.Message).WithOne(m => m.Event).HasForeignKey<PlannedEvent>(e => e.MessageId).OnDelete(DeleteBehavior.Cascade);

        // Upcoming events: WHERE starts_at > @since ORDER BY starts_at
        builder.HasIndex(e => e.StartsAt);

        // Reminders that are due. Only the events still waiting for one are in the index.
        builder.HasIndex(e => e.RemindAt).HasFilter("remind_at IS NOT NULL");
    }
}
