namespace FishSupplyChain.Dtos
{
    public class ProcessorShipmentDto
    {
        public string ProcessorId { get; set; } = string.Empty;
        public DateTime ProcessingDateTime { get; set; }
        public string ProcessingMethod { get; set; } = string.Empty;
        public string PackagingType { get; set; } = string.Empty;
        public string StorageConditions { get; set; } = string.Empty;
        public int NumberOfPackages { get; set; }
        public decimal TotalWeight { get; set; }
        public decimal Price { get; set; }
        public int ShipmentIdOnBlockChainFromFarmer { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
