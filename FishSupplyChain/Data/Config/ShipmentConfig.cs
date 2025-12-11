using FishSupplyChain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishSupplyChain.Data.Config
{
    public class ShipmentConfig : IEntityTypeConfiguration<ShipmentEntity>
    {
        public void Configure(EntityTypeBuilder<ShipmentEntity> builder)
        {
            builder.ToTable("Shipments");

            // Primary Key
            builder.HasKey(s => s.Id);
            builder.Property(s => s.Id).UseIdentityColumn();

            // Required fields
            builder.Property(s => s.Price)
                   .IsRequired()
                   //.HasColumnType("decimal(18,2)");
                   .HasColumnType("numeric(18, 2)");

            builder.Property(s => s.Weight)
                   .IsRequired()
                   //.HasColumnType("decimal(18,2)");
                   .HasColumnType("numeric(18, 2)");

            builder.Property(s => s.IpfsHash)
                   .HasMaxLength(255);

            builder.Property(s => s.BlockchainTransactionHash)
                   .HasMaxLength(255);

            builder.Property(s => s.IdOnBlockchain)
                   .IsRequired();

            builder.Property(s => s.CreatedAt)
                   .IsRequired();

            // Relationships
            builder.HasOne(s => s.Pond)
                   .WithMany(p => p.Shipments) // assuming FishPondEntity has ICollection<ShipmentEntity> Shipments
                   .HasForeignKey(s => s.PondId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }
}

