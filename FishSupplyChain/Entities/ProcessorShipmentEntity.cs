namespace FishSupplyChain.Entities
{
    public class ProcessorShipmentEntity
    {
        public int Id { get; set; }
        public string ProcessorId { get; set; } = string.Empty;
        public DateTime ProcessingDateTime { get; set; }
        public string ProcessingMethod { get; set; } = string.Empty;
        public string PackagingType { get; set; } = string.Empty;
        public string StorageConditions { get; set; } = string.Empty;
        public int NumberOfPackages { get; set; }
        public decimal TotalWeight { get; set; }
        public decimal Price { get; set; }
        public int IdOnBlockchain { get; set; }
        public bool IsPaid { get; set; } = false;
        public bool InTransit { get; set; } = false;
        public string? GivenToTransporterHash { get; set; }
        public string? PaidForByBuyerHash { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Blockchain / IPFS linkage
        public string IpfsHash { get; set; } = string.Empty;
        public string TransactionHash { get; set; } = string.Empty;
        public int UserId { get; set; }  // Who submitted this
        public UserEntity User { get; set; }
    }
}
