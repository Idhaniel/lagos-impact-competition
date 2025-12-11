using FishSupplyChain.Data;
using FishSupplyChain.Dtos;
using FishSupplyChain.Entities;
using FishSupplyChain.Enums;
using FishSupplyChain.Helpers;
using FishSupplyChain.Types.CustomExceptionTypes;
using Microsoft.EntityFrameworkCore;
using Nethereum.Contracts;
using System.Text.Json;

namespace FishSupplyChain.Services
{
    public class ShipmentService(
        FishSupplyChainDbContext dbContext, 
        IIpfsService ipfsService,
        FishSupplyChainContractService contractService) : IShipmentService
    {
        public async Task<int> CreateShipmentAsync(int userId, CreateShipmentDto request)
        {
            // Validate pond ownership
            var pond = await dbContext.Ponds
                .Include(p => p.FishFarm)
                .FirstOrDefaultAsync(p => p.Id == request.PondId && p.FishFarm.UserId == userId);

            if (pond == null)
            {
                throw new NotFoundException("Pond not found or not owned by this user.");
            }

            // Take the user's pk from the database
            string? pk = await dbContext.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Wallet.PrivateKey)
                .FirstOrDefaultAsync();
            if (pk is null)
            {
                throw new NotFoundException("User pk not found");
            }

            // Query sensor logs
            var logs = await dbContext.SensorReadings
                //.Include(r => r.Sensor)
                .Where(r => r.Sensor.PondId == request.PondId &&
                            r.Timestamp >= request.StartTime &&
                            r.Timestamp <= request.EndTime)
                .Select(r => new
                {
                    r.Temperature,
                    r.Humidity,
                    r.PHLevel,
                    r.OxygenLevel,
                    r.Timestamp
                })
                .ToListAsync();

            // Build shipment JSON
            var shipmentData = new
            {
                ShipmentMeta = new
                {
                    FarmName = pond.FishFarm.Name,
                    request.HarvestTime,
                    request.Weight,
                    request.Price,
                    request.Notes,
                    request.NumberOfFish,
                    request.Species,
                    request.HarvestMethod,
                    request.FeedTypeSchedule
                },
                SensorLogs = logs
            };
            var json = JsonSerializer.Serialize(shipmentData);
            Console.WriteLine(json);

            // Upload to IPFS
            var fileName = request.HarvestTime.ToString().Replace("/", "_").Replace(":", "-");
            string cid = await ipfsService.UploadJsonAsync(json, $"Shipment_{fileName}.json");

            Console.WriteLine($"IPFS done: Heres the result: {cid}");

            // Hash the data and sha make it compatible with solidity bytes32
            Console.WriteLine();
            Console.WriteLine("Starting to store on chain");
            string shipmentHash = KeccakHasher.Keccak256Hex(json);

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Shipment Hash {KeccakHasher.Keccak256Hex(json)}");
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();

            // Store on chain, wait for event to store something on DB
            var shipmentOnChain = await contractService.RecordShipmentAsync(pk, shipmentHash, request.Price);
            if (shipmentOnChain is null)
            {
                throw new Exception("Error storing shipment on blockchain");
            }

            // Store on DB
            var shipment = new ShipmentEntity
            {
                PondId = request.PondId,
                IpfsHash = cid,
                CreatedAt = request.HarvestTime,
                Price = request.Price,
                IdOnBlockchain = shipmentOnChain.ShipmentId,
                BlockchainTransactionHash = shipmentOnChain.TransactionHash,
                Weight = request.Weight,
                IsPaid = false,
                InTransit = false
            };

            dbContext.Shipments.Add(shipment);
            await dbContext.SaveChangesAsync();
            return shipment.Id;
        }

        public async Task<int> CreateProcessorShipmentAsync(int userId, ProcessorShipmentDto request)
        {
            var userRole = await dbContext.Users
                            .AsNoTracking()
                            .Where(u => u.Id == userId)
                            .Select(r => r.Role)
                            .FirstOrDefaultAsync();

            if (userRole != FishSupplyChainRole.Processor)
            {
                throw new UnauthorizedAccessException("Only processors can create processor shipments.");
            }
            string? pk = await dbContext.Users
                            .AsNoTracking()
                            .Where(u => u.Id == userId)
                            .Select(u => u.Wallet.PrivateKey)
                            .FirstOrDefaultAsync();
            if (pk is null)
            {
                throw new NotFoundException("User pk not found");
            }
            string? prevCid = await dbContext.Shipments
                                    .AsNoTracking()
                                    .Where(s => s.IdOnBlockchain == request.ShipmentIdOnBlockChainFromFarmer)
                                    .Select(s => s.IpfsHash)
                                    .FirstOrDefaultAsync();
            var processorEmail = await dbContext.Users
                                    .AsNoTracking()
                                    .Where(u => u.Id == userId)
                                    .Select(u => u.Email)
                                    .FirstOrDefaultAsync();
            var shipmentData = new
            {
                ProcessorMeta = new
                {
                    ProcessorId = processorEmail,
                    request.ProcessingDateTime,
                    request.ProcessingMethod,
                    request.PackagingType,
                    request.StorageConditions,
                    request.NumberOfPackages,
                    prevCid
                }
            };
            var json = JsonSerializer.Serialize(shipmentData);
            Console.WriteLine(json);
            // ✅ Upload to IPFS
            var fileName = request.ProcessingDateTime.ToString().Replace("/", "_").Replace(":", "-");
            string cid = await ipfsService.UploadJsonAsync(json, $"ProcessorShipment_{fileName}.json");

            Console.WriteLine($"IPFS done: Heres the result: {cid}");

            // ✅ Hash the data for solidity bytes32
            Console.WriteLine();
            Console.WriteLine("Starting to store on chain");
            string shipmentHash = KeccakHasher.Keccak256Hex(json);

            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine($"Shipment Hash {shipmentHash}");
            Console.WriteLine();
            Console.WriteLine();
            Console.WriteLine();

            // ✅ Store on chain
            var shipmentOnChain = await contractService.RecordShipmentAsync(pk, shipmentHash, request.Price);
            // Notice: Processor shipment might not have a price here. 
            // If it should, replace `0` with request.Price if you add that later.

            if (shipmentOnChain is null)
            {
                throw new Exception("Error storing shipment on blockchain");
            }

            // ✅ Store in DB
            var shipment = new ShipmentEntity
            {
                // Processor shipment may not have PondId
                PondId = null,
                IpfsHash = cid,
                CreatedAt = request.ProcessingDateTime,
                Price = 0, // Or make it nullable in your entity if processors don't sell directly
                IdOnBlockchain = shipmentOnChain.ShipmentId,
                BlockchainTransactionHash = shipmentOnChain.TransactionHash,
                Weight = 0, // No weight from processor unless you decide to add it later
                IsPaid = false,
                InTransit = false
            };

            dbContext.Shipments.Add(shipment);
            await dbContext.SaveChangesAsync();
            return shipment.Id;
        }
        public async Task<string> GetShipmentDocumentAsync(string cid)
        {
            string json = await ipfsService.GetContentFromCid(cid);
            return json;
        }
        public async Task<string> CreateShipmentHistoryAsync(int shipmentId)
        {
            // 1️ Fetch shipment and related data
            var shipment = await dbContext.Shipments
                .Include(s => s.Pond)
                    .ThenInclude(p => p.FishFarm)
                .FirstOrDefaultAsync(s => s.Id == shipmentId);

            if (shipment is null)
                throw new NotFoundException("Shipment not found");

            // 2️⃣ Build detailed history as a list of events
            var historyEvents = new List<object>();

            // Created event
            historyEvents.Add(new
            {
                Status = "Created",
                Location = shipment.Pond.FishFarm.Location,
                Timestamp = shipment.CreatedAt,
                Price = shipment.Price,
                Weight = shipment.Weight
            });

            // Paid event
            if (shipment.IsPaid)
            {
                historyEvents.Add(new
                {
                    Status = "Paid",
                    Location = shipment.Pond.FishFarm.Location,
                    Timestamp = DateTime.UtcNow, // Or blockchain block timestamp if you have it
                    TransactionHash = shipment.PaidForByBuyerHash,
                    Amount = shipment.Price
                });
            }

            // InTransit event
            if (shipment.InTransit)
            {
                historyEvents.Add(new
                {
                    Status = "InTransit",
                    Location = shipment.Pond.FishFarm.Location,
                    Timestamp = DateTime.UtcNow,
                    TransactionHash = shipment.GivenToTransporterHash
                });
            }

            // 3️⃣ Wrap everything into a JSON-friendly object
            var shipmentHistory = new
            {
                ShipmentId = shipment.Id,
                IdOnBlockchain = shipment.IdOnBlockchain,
                IpfsHash = shipment.IpfsHash,
                Pond = new
                {
                    shipment.Pond.Id,
                    shipment.Pond.Name,
                    FishFarm = new
                    {
                        shipment.Pond.FishFarm.Id,
                        shipment.Pond.FishFarm.Name,
                        shipment.Pond.FishFarm.Location
                    }
                },
                HistoryEvents = historyEvents
            };

            // 4️⃣ Serialize to JSON
            var json = System.Text.Json.JsonSerializer.Serialize(
                shipmentHistory,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true }
            );

            // 5️⃣ Upload to IPFS via your service
            string fileName = $"shipment_{shipment.Id}_history.json";
            var cid = await ipfsService.UploadJsonAsync(json, fileName);

            return cid;
        }

    }
}
