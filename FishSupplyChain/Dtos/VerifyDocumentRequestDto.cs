namespace FishSupplyChain.Dtos
{
    public class VerifyDocumentRequestDto
    {
        public int ShipmentIdOnBlockchain { get; set; }
        public string IpfsCID { get; set; }
    }
}
