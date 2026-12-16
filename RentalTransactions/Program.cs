using RentalCredits.Grpc;
var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "assignment-config.json"),
    optional: false,
    reloadOnChange: false);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddGrpcClient<CapacityService.CapacityServiceClient>(options =>
{
    options.Address = new Uri(builder.Configuration["CapacityUrl"] ?? "http://localhost:5001");
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.MapGet("/test", async (CapacityService.CapacityServiceClient client) =>
{
    var reply = await client.GetRemainingAsync(new GetRemainingRequest { ResourceId = "4359-R1" });
    return reply.Remaining;
});

app.Run();
