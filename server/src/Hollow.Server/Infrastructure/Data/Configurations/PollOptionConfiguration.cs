using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class PollOptionConfiguration : IEntityTypeConfiguration<PollOption>
{
    public void Configure(EntityTypeBuilder<PollOption> builder)
    {
        builder.HasIndex(o => new { o.MessageId, o.Position }).IsUnique();
        builder.Property(o => o.Text).HasMaxLength(100);
        builder.HasOne(o => o.Poll).WithMany(p => p.Options).HasForeignKey(o => o.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}
