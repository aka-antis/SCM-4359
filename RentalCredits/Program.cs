using RentalCredits.Store;
var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "assignment-config.json"),
    optional: false,
    reloadOnChange: false);

// Add services to the container.
if (!int.TryParse(builder.Configuration["assignmentNumber"], out var assignmentNumber) ||
    !long.TryParse(builder.Configuration["initialCapacity"], out var capacity))
{
    throw new InvalidOperationException("assignmentNumber and initialCapacity must be configured.");
}

var store = new CapacityStore(assignmentNumber, capacity);
builder.Services.AddSingleton(store);
builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();


var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
