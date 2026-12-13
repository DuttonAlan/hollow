using Hollow.Server.Infrastructure.Data.Entities;
using Hollow.Server.Infrastructure.LinkPreviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Hollow.Server.Infrastructure.Data.Configurations;

public class LinkPreviewConfiguration : IEntityTypeConfiguration<LinkPreview>
{
    public void Configure(EntityTypeBuilder<LinkPreview> builder)
    {
        builder.HasIndex(p => p.MessageId);
        builder.Property(p => p.Url).HasMaxLength(MessageLinks.MaxUrlLength);
        builder.Property(p => p.Title).HasMaxLength(PageMetadata.MaxTitleLength);
        builder.Property(p => p.Description).HasMaxLength(PageMetadata.MaxDescriptionLength);
        builder.Property(p => p.SiteName).HasMaxLength(PageMetadata.MaxSiteNameLength);
        builder.Property(p => p.ImageKey).HasMaxLength(255);

        // Deleting a message keeps the rows, so LinkPreviewService still knows which images to delete.
        builder.HasOne(p => p.Message).WithMany(m => m.LinkPreviews).HasForeignKey(p => p.MessageId).OnDelete(DeleteBehavior.SetNull);
    }
}
