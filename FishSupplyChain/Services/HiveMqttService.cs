using FishSupplyChain.Data;
using FishSupplyChain.Dtos;
using HiveMQtt.Client;
using HiveMQtt.MQTT5.Types;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace FishSupplyChain.Services
{
    public class HiveMqttService : BackgroundService
    {
        private HiveMQClient client;
        private readonly IServiceScopeFactory scopeFactory;
        private readonly HiveMQqtSettings hiveMQqtSettings;
        private readonly ILogger<HiveMqttService> logger;
        private readonly Dictionary<string, Func<string, IServiceScope, Task>> topicHandlers;
        private readonly WebSocketManagerService wsManager;

        public HiveMqttService(
            IServiceScopeFactory _scopeFactory, 
            IOptions<HiveMQqtSettings> _hiveMQqtSettings,
            ILogger<HiveMqttService> _logger,
            WebSocketManagerService _wsManager)
        {
            scopeFactory = _scopeFactory;
            hiveMQqtSettings = _hiveMQqtSettings.Value;
            logger = _logger;
            wsManager = _wsManager;

            topicHandlers = new Dictionary<string, Func<string, IServiceScope, Task>>
            {
                { "sensors/pond", HandlePondSensorDataAsync },
                { "sensors/energy", HandleEnergySensorDataAsync },
                { "sensors/gps", HandleGpsSensorDataAsync }
            };
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // 1.  Configure the MQTT client options
            var options = new HiveMQClientOptionsBuilder()
                .WithBroker(Environment.GetEnvironmentVariable("HIVEMQ_BROKER") ?? hiveMQqtSettings.Broker)
                .WithPort(int.Parse(Environment.GetEnvironmentVariable("HIVEMQ_PORT") ?? hiveMQqtSettings.Port.ToString()))
                .WithUseTls(true)
                .WithUserName(Environment.GetEnvironmentVariable("HIVEMQ_USERNAME") ?? hiveMQqtSettings.Username)
                .WithPassword(Environment.GetEnvironmentVariable("HIVEMQ_PASSWORD") ?? hiveMQqtSettings.Password)
                .Build();

            client = new HiveMQClient(options);

            // 2. Set up event handlers
            client.OnMessageReceived += async (sender, args) =>
            {
                string? topic = args.PublishMessage.Topic;
                string? message = args.PublishMessage.PayloadAsString;

                if (string.IsNullOrWhiteSpace(message))
                {
                    logger.LogWarning("Empty payload received on topic {Topic}", topic);
                    return;
                }

                // Save the message to the database

                // Create a scope to access the database context
                using var scope = scopeFactory.CreateScope();

                if (topicHandlers.TryGetValue(topic, out var handler))
                {
                    await handler(message, scope);
                }
                else
                {
                    logger.LogWarning("No handler found for topic {Topic}", topic);
                }                               
            };

            // 3. Connect to the MQTT broker
            var connectResult = await client.ConnectAsync().ConfigureAwait(false);

            // Configure the subscriptions we want and subscribe
            var builder = new SubscribeOptionsBuilder();
            foreach (var topic in topicHandlers.Keys)
            {
                builder.WithSubscription(topic, QualityOfService.AtLeastOnceDelivery);
            }
            var subscribeOptions = builder.Build();
            var subscribeResult = await client.SubscribeAsync(subscribeOptions);

            // 4. Keep the service running and observe cancellation
            stoppingToken.Register(() => logger.LogInformation("Stopping MQTT service..."));

 
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(1000, stoppingToken); // heartbeat
            }         

            logger.LogInformation("MQTT service cancellation requested.");
            
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            if (client != null && client.IsConnected())
            {
                await client.DisconnectAsync();
            }
            await base.StopAsync(cancellationToken);
        }

        private async Task HandlePondSensorDataAsync(string message, IServiceScope scope)
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<FishSupplyChainDbContext>();
            try 
            {
                var sensorData = JsonSerializer.Deserialize<SensorReadingDto>(message, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (sensorData is null)
                {
                    logger.LogWarning("Received null pond sensor data");
                    return;
                }

                if (sensorData.SensorId <= 0)
                {
                    logger.LogWarning("Invalid SensorId in pond sensor data");
                    return;
                }

                if (sensorData.Timestamp == default)
                {
                    logger.LogWarning("Missing timestamp in pond sensor data");
                    return;
                }
                logger.LogInformation($"Received message from Sensor {sensorData.SensorId} at {sensorData.Timestamp}");
                logger.LogInformation($"Received message: {sensorData}");

                // Find the sensor in the database
                var sensor = await dbContext.PondSensors.FirstOrDefaultAsync(s => s.Id == sensorData.SensorId);
                if (sensor == null)
                {
                    logger.LogWarning("Sensor with ID {SensorId} not found in database", sensorData.SensorId);
                    return;
                }

                // Ensure the sensor is linked to a pond and farm
                var pond = await dbContext.PondSensors  
                    .Where(s => s.Id == sensorData.SensorId)
                    .Select(s => s.Pond)
                    .FirstOrDefaultAsync();
                if (pond == null)
                {
                    logger.LogWarning("Pond for Sensor ID {SensorId} not found in database", sensorData.SensorId);
                    return;
                }

                // Create a new SensorReadingEntity
                //dbContext.SensorReadings.Add(new()
                //{
                //    SensorId = sensorData.SensorId,
                //    Temperature = sensorData.Temperature,
                //    Humidity = sensorData.Humidity,
                //    PHLevel = sensorData.PHLevel,
                //    OxygenLevel = sensorData.OxygenLevel,
                //    Timestamp = sensorData.Timestamp
                //});
                //Save the reading to the database
                //await dbContext.SaveChangesAsync();
                logger.LogInformation("Saved pond sensor data for Sensor ID {SensorId}", sensorData.SensorId);
                await wsManager.BroadcastToPondAsync(pond.Id, JsonSerializer.Serialize(sensorData));
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Failed to deserialize pond sensor data: {Message}", message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing pond sensor data: {Message}", message);
            }
        }

        private async Task HandleEnergySensorDataAsync(string message, IServiceScope scope)
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<FishSupplyChainDbContext>();
            try
            {
                var sensorData = JsonSerializer.Deserialize<EnergyReadingDto>(message, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
                if (sensorData == null)
                {
                    logger.LogWarning("Received null or invalid energy sensor data");
                    return;
                }
                logger.LogInformation($"Received message from Energy Sensor for farm {sensorData.FarmId} at {sensorData.Timestamp}");
                logger.LogInformation($"Received message: {sensorData}");

                // Find the farm in the database
                var farm = await dbContext.Farms.FirstOrDefaultAsync(s => s.Id == sensorData.FarmId);
                if (farm == null)
                {
                    logger.LogWarning("Energy Sensor for farm with ID {SensorId} not found in database", sensorData.FarmId);
                    return;
                }
                // Create a new EnergySensorReadingEntity
                //dbContext.EnergyReadings.Add(new()
                //{
                //    FarmId = sensorData.FarmId,
                //    Voltage = sensorData.Voltage,
                //    Current = sensorData.Current,
                //    Power = sensorData.Power,
                //    Energy = sensorData.Energy,
                //    Frequency = sensorData.Frequency,
                //    PowerFactor = sensorData.PowerFactor,
                //    Timestamp = sensorData.Timestamp
                //});
                // Save the reading to the database
                //await dbContext.SaveChangesAsync();
                logger.LogInformation("Saved energy sensor data for Farm ID {FarmId}", sensorData.FarmId);
                await wsManager.BroadcastToFarmAsync(farm.Id, JsonSerializer.Serialize(sensorData));
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Failed to deserialize energy sensor data: {Message}", message);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error processing energy sensor data: {Message}", message);
            }
        }
        private async Task HandleGpsSensorDataAsync(string message, IServiceScope scope)
        {
            logger.LogWarning("Received GPS data, but GPS handler is not implemented yet.");
            await Task.CompletedTask;
        }
    }
}





// Publish a message
//var publishResult = await client.PublishAsync("topic1/example", "This is the server");