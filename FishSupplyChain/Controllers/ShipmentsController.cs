using FishSupplyChain.Data;
using FishSupplyChain.Dtos;
using FishSupplyChain.Entities;
using FishSupplyChain.Helpers;
using FishSupplyChain.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nethereum.Contracts.QueryHandlers.MultiCall;
using System.Security.Claims;

namespace FishSupplyChain.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ShipmentsController : ControllerBase
    {
        private readonly IShipmentService shipmentService;


        public ShipmentsController(IShipmentService _shipmentService) 
        { 
            shipmentService = _shipmentService;
        }

        [HttpPost]
        public async Task<ActionResult<ApiResponseDto>> CreateShipment([FromBody] CreateShipmentDto request, FishSupplyChainDbContext dbContext)
        {
            // Check if authorized (disallow if not)
            var subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }

            var shipmentId = await this.shipmentService.CreateShipmentAsync(userId, request);

            
            var shipment = await dbContext.Shipments.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shipmentId);
            if (shipment is null)
            {
                return NotFound(new ErrorResponseDto<string> { Errors = "Shipment not found after creation", StatusCode = StatusCodes.Status404NotFound });
            }

            // Store the merged data on IPFS

            // Hash the merged data and store it on the blockchain

            // Blockchain emits event thats stored n the database
            return Created("", new SuccessResponseDto<ShipmentEntity> { StatusCode = StatusCodes.Status200OK, Data = shipment });
        }

        [HttpPost("processor")]
        public async Task<ActionResult<ApiResponseDto>> CreateProcessorShipment([FromBody] ProcessorShipmentDto request, FishSupplyChainDbContext dbContext)
        {
            // Check if authorized (disallow if not)
            var subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }
            var shipmentId = await this.shipmentService.CreateProcessorShipmentAsync(userId, request);
            var shipment = await dbContext.Shipments.AsNoTracking().FirstOrDefaultAsync(s => s.Id == shipmentId);
            if (shipment is null)
            {
                return NotFound(new ErrorResponseDto<string> { Errors = "Shipment not found after creation", StatusCode = StatusCodes.Status404NotFound });
            }

            // Store the merged data on IPFS

            // Hash the merged data and store it on the blockchain

            // Blockchain emits event thats stored n the database
            return Created("", new SuccessResponseDto<ShipmentEntity> { StatusCode = StatusCodes.Status200OK, Data = shipment });
        }

        [HttpGet("doc")]
        public async Task<ActionResult<ApiResponseDto>> GetShipmentDocument([FromQuery] string cid)
        {
            var result = await this.shipmentService.GetShipmentDocumentAsync(cid);
            Console.WriteLine(result);
            var hash = KeccakHasher.Keccak256Hex(result);
            Console.WriteLine(hash);
            return Ok(result);
        }

        [HttpPost("doc")]
        public ActionResult<ApiResponseDto> GetHashedShipmentDocument([FromBody] DocumentRequestDto request)
        {
            Console.WriteLine(request.Doc);
            var result = KeccakHasher.Keccak256Hex(request.Doc);
            Console.WriteLine(result);
            return Ok(new SuccessResponseDto<string> { StatusCode = StatusCodes.Status200OK, Data = result });
        }

        [HttpPost("verify")]
        public async Task<ActionResult<ApiResponseDto>> VerifyShipmentDocument(FishSupplyChainContractService contractService, [FromBody] VerifyDocumentRequestDto request)
        {
            var doc = await this.shipmentService.GetShipmentDocumentAsync(request.IpfsCID);
            var hashFromIPFS = KeccakHasher.Keccak256Hex(doc);
            var hashOnChain = await contractService.GetShipmentHashAsync(request.ShipmentIdOnBlockchain);

            bool isValid = hashFromIPFS.Equals(hashOnChain, StringComparison.OrdinalIgnoreCase);

            return Ok(new SuccessResponseDto<bool> { StatusCode = StatusCodes.Status200OK, Data = isValid });
        }

        [AllowAnonymous]
        // Verify via QR
        [HttpGet("verify")]
        public async Task<IActionResult> VerifyShipmentDocumentQr(
        [FromServices] FishSupplyChainContractService contractService,
        [FromQuery] string shipmentId,
        [FromQuery] string cid)
        {
            // Fetch from IPFS
            var doc = await this.shipmentService.GetShipmentDocumentAsync(cid);
            var hashFromIPFS = KeccakHasher.Keccak256Hex(doc);

            // Fetch from blockchain
            var hashOnChain = await contractService.GetShipmentHashAsync(int.Parse(shipmentId));

            Console.WriteLine(hashOnChain);
            bool isValid = hashFromIPFS.Equals(hashOnChain, StringComparison.OrdinalIgnoreCase);
            Console.WriteLine(isValid);
            if (isValid)
            {
                return Redirect($"https://ipfs.io/ipfs/{cid}");
            }
            else
            {
                return Content("❌ Verification failed. Hash mismatch.");
            }
        }


        [HttpGet("generate-qr")]
        public IActionResult GenerateQr([FromQuery] string shipmentId, [FromQuery] string cid, IConfiguration config)
        {
            QRService _qrService = new QRService();
            string? configuredBaseUrl = Environment.GetEnvironmentVariable("APP_BASE_URL")
                                        ?? config["AppSettings:BaseUrl"];

            string baseUrl = !string.IsNullOrWhiteSpace(configuredBaseUrl) ? configuredBaseUrl : $"{Request.Scheme}://{Request.Host}"; // Or read from config
            var qrBytes = _qrService.GenerateShipmentQr(shipmentId, cid, baseUrl);

            return File(qrBytes, "image/png");
        }

        //[HttpGet("history/{shipmentId}")]
        //public async Task<ActionResult<ApiResponseDto>> GetShipmentHistory([FromRoute] int shipmentId, FishSupplyChainDbContext dbContext)
        //{
        //    var history = await dbContext.ShipmentHistories
        //        .AsNoTracking()
        //        .Where(h => h.ShipmentId == shipmentId)
        //        .OrderByDescending(h => h.Timestamp)
        //        .ToListAsync();
        //    return Ok(new SuccessResponseDto<List<ShipmentHistoryEntity>> { StatusCode = StatusCodes.Status200OK, Data = history });
        //}
    }
}
