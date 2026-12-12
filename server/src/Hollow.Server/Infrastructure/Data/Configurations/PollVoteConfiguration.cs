using Hollow.Server.Infrastructure.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class PollVoteConfiguration : IEntityTypeConfiguration<PollVote>
{
    public void Configure(EntityTypeBuilder<PollVote> builder)
    {
        // The key starts with option_id, which also serves loading an option's votes.
        builder.HasKey(v => new { v.OptionId, v.UserId });
        builder.HasOne(v => v.Option).WithMany(o => o.Votes).HasForeignKey(v => v.OptionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.User).WithMany().HasForeignKey(v => v.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
