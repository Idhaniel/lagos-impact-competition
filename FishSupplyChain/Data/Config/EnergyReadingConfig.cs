using FishSupplyChain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishSupplyChain.Data.Config
{
    public class EnergyReadingConfig : IEntityTypeConfiguration<EnergySensorReadingEntity>
    {
        public void Configure(EntityTypeBuilder<EnergySensorReadingEntity> builder)
        {
            builder.ToTable("EnergyReadings");
            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).UseIdentityColumn();

            builder.Property(e => e.Voltage).IsRequired();
            builder.Property(e => e.Current).IsRequired();
            builder.Property(e => e.Power).IsRequired();
            builder.Property(e => e.Energy).IsRequired();
            builder.Property(e => e.Frequency).IsRequired();
            builder.Property(e => e.PowerFactor).IsRequired();
            builder.Property(e => e.Timestamp).IsRequired();

            builder.HasOne(e => e.Farm)
                   .WithMany(f => f.EnergyReadings)
                   .HasForeignKey(e => e.FarmId)
                   .IsRequired();
        }
    }
}
