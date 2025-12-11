namespace FishSupplyChain.Entities
{
    public class FishPondEntity
    {
        public int Id { get; set; }
        public int FishFarmId { get; set; }
        public FishFarmEntity FishFarm { get; set; }
        public string Name { get; set; }
        public string Species { get; set; }
        public int NumberOfFish { get; set; }
        public double? SizeInSquareMeters { get; set; }
        public ICollection<ShipmentEntity> Shipments { get; set; }
        public PondSensorEntity Sensor { get; set; }
    }
}
