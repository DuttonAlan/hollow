using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class PollConfiguration : IEntityTypeConfiguration<Poll>
{
    public void Configure(EntityTypeBuilder<Poll> builder)
    {
        builder.HasKey(p => p.MessageId);
        builder.HasOne(p => p.Message).WithOne(m => m.Poll).HasForeignKey<Poll>(p => p.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}
