using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.Gifs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class GifConfiguration : IEntityTypeConfiguration<Gif>
{
    public void Configure(EntityTypeBuilder<Gif> builder)
    {
        builder.HasKey(g => g.MessageId);
        builder.Property(g => g.Slug).HasMaxLength(Klipy.MaxSlugLength);
        builder.Property(g => g.Title).HasMaxLength(Klipy.MaxTitleLength);
        builder.Property(g => g.Url).HasMaxLength(Klipy.MaxUrlLength);
        builder.HasOne(g => g.Message).WithOne(m => m.Gif).HasForeignKey<Gif>(g => g.MessageId).OnDelete(DeleteBehavior.Cascade);
    }
}
