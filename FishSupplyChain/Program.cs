using FishSupplyChain;
using FishSupplyChain.Data;
using FishSupplyChain.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Net.WebSockets;
using System.Reflection;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Temporarily unconfigure the 20 seconds request timeout for debugging purposes.
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(2);
    serverOptions.Limits.RequestHeadersTimeout = TimeSpan.FromMinutes(2);
});

// Add services to the container.

// JWT Authentication Services
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // disable in production
    options.SaveToken = true; // hmmmm
    options.TokenValidationParameters = new TokenValidationParameters
    {
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("JWT_KEY") ?? builder.Configuration["JWT-Config:Key"])),
        ValidIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? builder.Configuration["JWT-Config:Issuer"],
        ValidAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? builder.Configuration["JWT-Config:Audience"],
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true
    };
});

builder.Services.AddAuthorization();

// Database Services
//builder.Services.AddDbContext<FishSupplyChainDbContext>(options =>
//{
//    options.UseSqlServer(Environment.GetEnvironmentVariable("DB_CONNECTION") ?? builder.Configuration.GetConnectionString("FishSupplyChainDatabase"));
//});

builder.Services.AddDbContext<FishSupplyChainDbContext>(options =>
{
    options.UseNpgsql(
        Environment.GetEnvironmentVariable("DB_CONNECTION")
        ?? builder.Configuration.GetConnectionString("FishSupplyChainDatabase"));
});

// Configuration settings
builder.Services.Configure<BlockchainSettings>(builder.Configuration.GetSection("BlockchainSettings"));
builder.Services.Configure<HiveMQqtSettings>(builder.Configuration.GetSection("HiveMQConnectionSettings"));

builder.Services.AddScoped<FishSupplyChainContractService>(); // Was singleton before. Make sure to change back when repository pattern is implemented.
builder.Services.AddSingleton<WebSocketManagerService>();

// Helper Services
builder.Services.AddScoped<PasswordHandlerService>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IShipmentService, ShipmentService>();

builder.Services.AddControllers().AddNewtonsoftJson();

// Http Client for IPFS
builder.Services.AddHttpClient<IIpfsService, IpfsService>();

// Documentation services
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(); 
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    var xmlFilename = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFilename));
});

// Add the HiveMQtt service
builder.Services.AddHostedService<HiveMqttService>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173") // React dev server
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});


var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var dbContext = services.GetRequiredService<FishSupplyChainDbContext>();
    var passwordHandler = services.GetRequiredService<PasswordHandlerService>();
    await PopulateDb.PopulateAsync(dbContext, passwordHandler);
}

app.UseSwagger();
app.UseSwaggerUI();
app.MapOpenApi();
// Configure the HTTP request pipeline.
//if (app.Environment.IsDevelopment())
//{
//    app.UseSwagger();
//    app.UseSwaggerUI();
//    app.MapOpenApi();
//}
app.UseCors("AllowFrontend");

app.UseWebSockets();
// app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
app.Urls.Add($"http://*:{port}");

app.Map("/ws", async context =>
{
    var wsManager = context.RequestServices.GetRequiredService<WebSocketManagerService>();

    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var token = context.Request.Query["access_token"].ToString();
    if (string.IsNullOrEmpty(token))
    {
        context.Response.StatusCode = 401;
        return;
    }

    var handler = new JwtSecurityTokenHandler();
    try
    {
        var claimsPrincipal = handler.ValidateToken(token, new TokenValidationParameters
        {
            ValidIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? builder.Configuration["JWT-Config:Issuer"],
            ValidAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? builder.Configuration["JWT-Config:Audience"],
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(Environment.GetEnvironmentVariable("JWT_KEY") ?? builder.Configuration["JWT-Config:Key"]))
        }, out _);

        //  Get the userId
        var userId = int.Parse(claimsPrincipal.FindFirst(ClaimTypes.NameIdentifier).Value);

        //  Load farms and ponds they own from DB
        using var scope = context.RequestServices.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FishSupplyChainDbContext>();

        var farms = await db.Farms.Where(f => f.UserId == userId).ToListAsync();
        var ponds = await db.Ponds.Where(p => farms.Select(f => f.Id).Contains(p.FishFarmId)).ToListAsync();

        // Accept WS and register socket
        var socket = await context.WebSockets.AcceptWebSocketAsync();

        foreach (var farm in farms)
            wsManager.AddFarmSocket(farm.Id, socket);

        foreach (var pond in ponds)
            wsManager.AddPondSocket(pond.Id, socket);

        // keep alive
        var buffer = new byte[1024 * 4];
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
            if (result.CloseStatus.HasValue)
                await socket.CloseAsync(result.CloseStatus.Value, result.CloseStatusDescription, CancellationToken.None);
        }
    }
    catch
    {
        context.Response.StatusCode = 401;
    }
});

app.Run();
