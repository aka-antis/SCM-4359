using RentalCredits.Services;
using RentalCredits.Store;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "assignment-config.json"),
    optional: false,
    reloadOnChange: false);

if (!int.TryParse(builder.Configuration["assignmentNumber"], out var assignmentNumber) ||
    !long.TryParse(builder.Configuration["initialCapacity"], out var capacity))
{
    throw new InvalidOperationException("assignmentNumber and initialCapacity must be configured.");
}

var store = new CapacityStore(assignmentNumber, capacity);
builder.Services.AddSingleton(store);
builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<CapacityGrpcService>();

app.Run();