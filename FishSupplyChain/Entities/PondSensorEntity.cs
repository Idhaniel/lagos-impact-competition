namespace FishSupplyChain.Entities
{
    public class PondSensorEntity
    {
        public int Id { get; set; }
        public int PondId { get; set; }
        public FishPondEntity Pond { get; set; }
        public ICollection<PondSensorReadingEntity> Readings { get; set; }
    }
}
