namespace FishSupplyChain.Dtos
{
    public class CreatePondDto
    {
        public string Name { get; set; }
        public string FishType { get; set; }
        public int NumberOfFish { get; set; }
        public double SizeInSquareMeters { get; set; }
        public bool AttachSensor { get; set; }
    }
}
