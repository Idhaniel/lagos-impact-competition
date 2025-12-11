using FishSupplyChain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishSupplyChain.Data.Config
{
    public class PondSensorConfig : IEntityTypeConfiguration<PondSensorEntity>
    {
        public void Configure(EntityTypeBuilder<PondSensorEntity> builder)
        {
            builder.ToTable("PondSensors");
            builder.HasKey(s => s.Id);

            builder.Property(s => s.Id).UseIdentityColumn();

            builder.HasOne(s => s.Pond)
                   .WithOne(p => p.Sensor)
                   .HasForeignKey<PondSensorEntity>(s => s.PondId)
                   .HasConstraintName("FK_Sensor_FishPond");
        }
    }
}
