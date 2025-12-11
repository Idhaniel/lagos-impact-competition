using FishSupplyChain.Dtos;

namespace FishSupplyChain.Services
{
    public interface IShipmentService
    {
        Task<int> CreateShipmentAsync(int userId, CreateShipmentDto shipment);
        Task<string> GetShipmentDocumentAsync(string cid);
        Task<int> CreateProcessorShipmentAsync(int userId, ProcessorShipmentDto request);
    }
}

