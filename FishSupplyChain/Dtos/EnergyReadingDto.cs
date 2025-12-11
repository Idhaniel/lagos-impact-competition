namespace FishSupplyChain.Dtos
{
    public class EnergyReadingDto
    {
        public int FarmId { get; set; }
        public double Voltage { get; set; }
        public double Current { get; set; }
        public double Power { get; set; }
        public double Energy { get; set; }
        public double Frequency { get; set; }
        public double PowerFactor { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
