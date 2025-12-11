using FishSupplyChain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FishSupplyChain.Data.Config
{
    public class PondSensorReadingConfig : IEntityTypeConfiguration<PondSensorReadingEntity>
    {
        public void Configure(EntityTypeBuilder<PondSensorReadingEntity> builder)
        {
            builder.ToTable("PondSensorReadings");
            builder.HasKey(sr => sr.Id);

            builder.Property(sr => sr.Id).UseIdentityColumn();

            builder.Property(sr => sr.Timestamp)
                   .IsRequired()
                   //.HasColumnType("datetime2");
                   .HasColumnType("timestamp");

            builder.Property(sr => sr.Temperature)
                   .IsRequired()
                   //.HasColumnType("decimal(5, 2)");
                   .HasColumnType("numeric(5, 2)");

            builder.Property(sr => sr.PHLevel)
                   .IsRequired()
                   //.HasColumnType("decimal(3, 2)");
                   .HasColumnType("numeric(3, 2)");

            builder.Property(sr => sr.OxygenLevel)
                   .IsRequired()
                   //.HasColumnType("decimal(5, 2)");
                   .HasColumnType("numeric(5, 2)");

            builder.HasOne(sr => sr.Sensor)
                   .WithMany(s => s.Readings)
                   .HasForeignKey(sr => sr.SensorId)
                   .HasConstraintName("FK_PondSensorReading_Sensor");
        }
    }
}
