namespace FishSupplyChain.Entities
{
    public class EnergySensorEntity
    {
        public int Id { get; set; }
        public int FarmId { get; set; }
        public FishFarmEntity Farm { get; set; }
        public ICollection<EnergySensorReadingEntity> Readings { get; set; }
    }
}
