using FishSupplyChain.Data;
using FishSupplyChain.Dtos;
using FishSupplyChain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace FishSupplyChain.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class FarmsController(FishSupplyChainDbContext _dbContext) : ControllerBase
    {
        //-------------------------------- Create Farm --------------------------------------
        /// <summary>
        /// Creates a new farm for the authenticated user.
        /// </summary>
        /// <remarks>
        /// This endpoint allows an authenticated and verified user to create a new farm entry.  
        /// The user must be authorized via a valid JWT containing their user ID claim.  
        /// If requested, a new energy sensor will also be attached to the farm upon creation, enabling the  
        /// collection of energy readings associated with the farm.
        /// 
        /// If the user does not exist, or the token claim is missing or invalid, appropriate error responses  
        /// are returned.
        /// 
        /// Sample request:
        /// 
        ///     POST /api/farms
        ///     {
        ///         "name": "Sunny Fish Farm",
        ///         "location": "Lagos, Nigeria",
        ///         "attachSensor": true
        ///     }
        /// 
        /// Sample successful response:
        /// 
        ///     {
        ///         "success": true,
        ///         "data": "Farm added successfully",
        ///         "statusCode": 201
        ///     }
        /// 
        /// Sample error response (missing/invalid claim):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Missing or invalid token claim",
        ///         "statusCode": 401
        ///     }
        /// 
        /// Sample error response (user not found):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "User does not exist",
        ///         "statusCode": 404
        ///     }
        /// </remarks>
        /// <param name="request">The farm creation details including name, location, and whether to attach a sensor.</param>
        /// <returns>A success response confirming farm creation, or an error response if creation fails.</returns>
        [HttpPost]
        [ProducesResponseType(typeof(SuccessResponseDto<string>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiResponseDto>> CreateFarm([FromBody] CreateFarmDto request)
        {
            // Check if authorized (disallow if not)
            Claim? subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }

            // Check if user exists
            bool userExists = await _dbContext.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "User does not exist",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }

            // Create the farm
            FishFarmEntity newFarm = new()
            {
                UserId = userId,
                Name = request.Name,
                Location = request.Location
            };

            // If they requested a sensor, create and attach one so they can receive energy readings
            if (request.AttachSensor)
            {
                newFarm.Sensor = new EnergySensorEntity
                {
                    Readings = []
                };
            }
            _dbContext.Farms.Add(newFarm);
            await _dbContext.SaveChangesAsync();
            return Created("", new SuccessResponseDto<string>
            {
                Data = "Farm added successfully",
                StatusCode = StatusCodes.Status201Created
            });
        }

        
        //-------------------------------- Get All Farms --------------------------------------
        /// <summary>
        /// Retrieves all farms belonging to the authenticated user.
        /// </summary>
        /// <remarks>
        /// This endpoint requires authentication via a valid JWT bearer token.  
        /// It returns a list of farms associated with the logged-in user, including farm details  
        /// such as ID, name, location, and the number of ponds.  
        /// 
        /// If the token claim is missing or invalid, an error response is returned.  
        /// 
        /// Sample request:
        /// 
        ///     GET /api/farms
        /// 
        /// Sample successful response:
        /// 
        ///     {
        ///         "success": true,
        ///         "data": [
        ///             {
        ///                 "id": 1,
        ///                 "name": "Sunny Fish Farm",
        ///                 "location": "Lagos, Nigeria",
        ///                 "numberOfPonds": 5
        ///             },
        ///             {
        ///                 "id": 2,
        ///                 "name": "Blue Waters",
        ///                 "location": "Abuja, Nigeria",
        ///                 "numberOfPonds": 2
        ///             }
        ///         ],
        ///         "statusCode": 200
        ///     }
        /// 
        /// Sample error response (missing/invalid claim):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Missing or invalid token claim",
        ///         "statusCode": 401
        ///     }
        /// </remarks>
        /// <returns>A success response containing the list of farms, or an error response if the request fails.</returns>
        [HttpGet]
        [ProducesResponseType(typeof(SuccessResponseDto<List<FarmResponseDto>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<ApiResponseDto>> GetAllFarms()
        {
            // Check if authorized (disallow if not)
            Claim? subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }

            List<FarmResponseDto> farms = await _dbContext.Farms
                .Where(f => f.UserId == userId)
                .Select(f => new FarmResponseDto
                {
                    Id = f.Id,
                    Name = f.Name,
                    Location = f.Location,
                    NumberOfPonds = f.Ponds.Count
                })
                .ToListAsync();
            return Ok(new SuccessResponseDto<List<FarmResponseDto>> { Data = farms, StatusCode = StatusCodes.Status200OK });
        }


        //-------------------------------- Get Farm By Id --------------------------------------
        /// <summary>
        /// Retrieves detailed information about a specific farm owned by the authenticated user,
        /// including its list of ponds.
        /// </summary>
        /// <remarks>
        /// This endpoint requires authentication via a valid JWT bearer token.  
        /// It returns farm details such as ID, name, and location, along with a list of ponds  
        /// belonging to the specified farm. Each pond includes details like ID, name, species,  
        /// and the number of fish.  
        /// 
        /// If the token claim is missing or invalid, or if the farm does not exist, appropriate  
        /// error responses are returned.  
        /// 
        /// Sample request:
        /// 
        ///     GET /api/farms/1
        /// 
        /// Sample successful response:
        /// 
        ///     {
        ///         "success": true,
        ///         "data": {
        ///             "id": 1,
        ///             "name": "Sunny Fish Farm",
        ///             "location": "Lagos, Nigeria",
        ///             "ponds": [
        ///                 {
        ///                     "id": 101,
        ///                     "name": "Pond A",
        ///                     "species": "Tilapia",
        ///                     "numberOfFish": 200
        ///                 },
        ///                 {
        ///                     "id": 102,
        ///                     "name": "Pond B",
        ///                     "species": "Catfish",
        ///                     "numberOfFish": 150
        ///                 }
        ///             ]
        ///         },
        ///         "statusCode": 200
        ///     }
        /// 
        /// Sample error response (missing/invalid claim):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Missing or invalid token claim",
        ///         "statusCode": 401
        ///     }
        /// 
        /// Sample error response (farm not found):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Farm not found",
        ///         "statusCode": 404
        ///     }
        /// </remarks>
        /// <param name="farmId">The ID of the farm to retrieve.</param>
        /// <returns>A success response containing the farm details and its ponds, or an error response if retrieval fails.</returns>
        [HttpGet("{farmId}")]
        [ProducesResponseType(typeof(SuccessResponseDto<FarmWithPondsResponseDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiResponseDto>> GetFarmById([FromRoute] int farmId)
        {
            // Check if authorized (disallow if not)
            Claim? subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }
            // Check if user exists
            bool userExists = await _dbContext.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "User does not exist",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }
            FarmWithPondsResponseDto? farm = await _dbContext.Farms
                .Where(f => f.Id == farmId && f.UserId == userId)
                .Select(f => new FarmWithPondsResponseDto
                {
                    Id = f.Id,
                    Name = f.Name,
                    Location = f.Location,
                    Ponds = f.Ponds
                        .Select(p => new PondResponseDto
                        {
                            Id = p.Id,
                            Name = p.Name,
                            Species = p.Species,
                            NumberOfFish = p.NumberOfFish
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (farm is null)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "Farm not found",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }
            return Ok(new SuccessResponseDto<FarmWithPondsResponseDto> { Data = farm, StatusCode = StatusCodes.Status200OK });
        }


        //-------------------------------- Create Pond --------------------------------------
        /// <summary>
        /// Creates a new pond within a specified farm owned by the authenticated user.
        /// </summary>
        /// <remarks>
        /// This endpoint requires authentication via a valid JWT bearer token.  
        /// It allows a user to add a new pond to one of their farms, including details such as  
        /// the pond name, size, fish species, and number of fish. Optionally, a sensor can be  
        /// attached to the pond for collecting readings.  
        /// 
        /// If the user does not exist, the farm does not belong to the user, or the token claim  
        /// is missing/invalid, appropriate error responses are returned.  
        /// 
        /// Sample request:
        /// 
        ///     POST /api/farms/1
        ///     {
        ///         "name": "Pond A",
        ///         "sizeInSquareMeters": 50,
        ///         "fishType": "Tilapia",
        ///         "numberOfFish": 200,
        ///         "attachSensor": true
        ///     }
        /// 
        /// Sample successful response:
        /// 
        ///     {
        ///         "success": true,
        ///         "data": "Pond added successfully",
        ///         "statusCode": 201
        ///     }
        /// 
        /// Sample error response (missing/invalid claim):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Missing or invalid token claim",
        ///         "statusCode": 401
        ///     }
        /// 
        /// Sample error response (farm not found):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Farm not found",
        ///         "statusCode": 404
        ///     }
        /// </remarks>
        /// <param name="farmId">The ID of the farm where the pond will be created.</param>
        /// <param name="request">The pond creation details including name, size, fish type, number of fish, and sensor option.</param>
        /// <returns>A success response confirming pond creation, or an error response if creation fails.</returns>
        [HttpPost("{farmId}")]
        [ProducesResponseType(typeof(SuccessResponseDto<string>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiResponseDto>> CreatePond([FromRoute] int farmId, [FromBody] CreatePondDto request)
        {
            // Check if authorized (disallow if not)
            Claim? subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }
            // Check if user exists
            bool userExists = await _dbContext.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "User does not exist",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }
            // Check if farm exists and belongs to user
            bool farmExists = await _dbContext.Farms.AnyAsync(f => f.Id == farmId && f.UserId == userId);
            if (!farmExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "Farm not found",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }
            // Create the pond
            FishPondEntity newPond = new()
            {
                FishFarmId = farmId,
                Name = request.Name,
                SizeInSquareMeters = request.SizeInSquareMeters,
                Species = request.FishType,
                NumberOfFish = request.NumberOfFish
            };

            // If they requested a sensor, create and attach one so they can receive energy readings
            if (request.AttachSensor)
            {
                newPond.Sensor = new PondSensorEntity
                {
                    Readings = []
                };
            }
            _dbContext.Ponds.Add(newPond);
            await _dbContext.SaveChangesAsync();
            return Created("", new SuccessResponseDto<string>
            {
                Data = "Pond added successfully",
                StatusCode = StatusCodes.Status201Created
            });
        }


        //-------------------------------- Get Pond By Id --------------------------------------
        /// <summary>
        /// Retrieves detailed information about a specific pond within a farm owned by the authenticated user.
        /// </summary>
        /// <remarks>
        /// This endpoint requires authentication via a valid JWT bearer token.  
        /// It returns detailed information about a pond, including its name, species, size, number of fish,  
        /// and the parent farm’s name and location.  
        /// 
        /// If the user does not exist, the farm does not belong to the user, or the pond cannot be found,  
        /// appropriate error responses are returned.  
        /// 
        /// Sample request:
        /// 
        ///     GET /api/farms/1/ponds/10
        /// 
        /// Sample successful response:
        /// 
        ///     {
        ///         "success": true,
        ///         "data": {
        ///             "pondName": "Pond A",
        ///             "species": "Tilapia",
        ///             "numberOfFish": 200,
        ///             "sizeInSquareMeters": 50,
        ///             "farmName": "Sunny Fish Farm",
        ///             "farmLocation": "Lagos, Nigeria"
        ///         },
        ///         "statusCode": 200
        ///     }
        /// 
        /// Sample error response (missing/invalid claim):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Missing or invalid token claim",
        ///         "statusCode": 401
        ///     }
        /// 
        /// Sample error response (farm not found):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Farm not found",
        ///         "statusCode": 404
        ///     }
        /// 
        /// Sample error response (pond not found):
        /// 
        ///     {
        ///         "success": false,
        ///         "errors": "Pond not found",
        ///         "statusCode": 404
        ///     }
        /// </remarks>
        /// <param name="farmId">The ID of the farm containing the pond.</param>
        /// <param name="pondId">The ID of the pond to retrieve.</param>
        /// <returns>A success response with pond details, or an error response if the request fails.</returns>
        [HttpGet("{farmId}/ponds/{pondId}")]
        [ProducesResponseType(typeof(SuccessResponseDto<PondDetailsResponseDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErrorResponseDto<string>), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiResponseDto>> GetPondById([FromRoute] int farmId, [FromRoute] int pondId)
        {
            // Check if authorized (disallow if not)
            Claim? subClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (subClaim is null || !int.TryParse(subClaim.Value, out int userId))
            {
                return Unauthorized(new ErrorResponseDto<string> { Errors = "Missing or invalid token claim", StatusCode = StatusCodes.Status401Unauthorized });
            }
            // Check if user exists
            bool userExists = await _dbContext.Users.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "User does not exist",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }

            // Check if farm exists and belongs to user
            bool farmExists = await _dbContext.Farms.AnyAsync(f => f.Id == farmId && f.UserId == userId);
            if (!farmExists)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "Farm not found",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }

            PondDetailsResponseDto? pond = await _dbContext.Ponds
                .Where(p => p.Id == pondId && p.FishFarm.UserId == userId && p.FishFarmId == farmId)
                .Select(p => new PondDetailsResponseDto
                {
                    PondName = p.Name,
                    Species = p.Species,
                    NumberOfFish = p.NumberOfFish,
                    SizeInSquareMeters = p.SizeInSquareMeters,
                    FarmName = p.FishFarm.Name,
                    FarmLocation = p.FishFarm.Location
                })
                .FirstOrDefaultAsync();

            if (pond is null)
            {
                return NotFound(new ErrorResponseDto<string>
                {
                    Errors = "Pond not found",
                    StatusCode = StatusCodes.Status404NotFound
                });
            }
            return Ok(new SuccessResponseDto<PondDetailsResponseDto> { Data = pond, StatusCode = StatusCodes.Status200OK });
        }

        // Attach sensor to farm manually if they didn't request one at creation
    }
}
