namespace FishSupplyChain.Entities
{
    public class ShipmentEntity
    {
        public int Id { get; set; }
        public decimal Price { get; set; }
        public decimal Weight { get; set; }
        public string IpfsHash { get; set; }
        public int IdOnBlockchain { get; set; }
        public bool IsPaid { get; set; } = false;
        public bool InTransit { get; set; } = false;
        public string BlockchainTransactionHash { get; set; }
        public string? GivenToTransporterHash { get; set; }
        public string? PaidForByBuyerHash { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? PondId { get; set; }
        public FishPondEntity? Pond { get; set; }
    }
}
