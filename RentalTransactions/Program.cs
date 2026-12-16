using Grpc.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using RentalCredits.Grpc;
using RentalTransactions.Models;
using System.Collections.Concurrent;
var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "assignment-config.json"),
    optional: false,
    reloadOnChange: false);

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddGrpcClient<CapacityService.CapacityServiceClient>(options =>
{
    options.Address = new Uri(builder.Configuration["CapacityUrl"] ?? "http://localhost:5001");
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

var rentals = new ConcurrentDictionary<string, Rental>();

app.MapPost("/api/rentals", async (RentalRequest request, CapacityService.CapacityServiceClient client) =>
{
    if (request.days < 1 || request.days > 4)
    {
        return Results.UnprocessableEntity("Rental days must be between 1 and 4.");
    }
    var credits = request.quantity * request.days;

    var id = Guid.NewGuid().ToString();
    try
    {
        await client.ReserveAsync(
            new ReserveRequest
            {
                RentalId = id,
                ResourceId = request.resourceId,
                Credits = credits
            },
            deadline: DateTime.UtcNow.AddSeconds(3));
    }
    catch (RpcException ex)
    {
        return ex.StatusCode switch
        {
            StatusCode.InvalidArgument => Results.BadRequest(ex.Status.Detail),
            StatusCode.NotFound => Results.NotFound(ex.Status.Detail),
            StatusCode.FailedPrecondition => Results.Conflict(ex.Status.Detail),
            _ => Results.Json("Credits service is unavailable", statusCode: 503)
        };
    }
    var rental = new Rental(id ,request.resourceId, request.renter, request.quantity, request.days, credits, "Active");
    rentals[id] = rental;

     return Results.Created($"/api/rentals/{id}", rental);
});

app.MapGet("/api/rentals/{id}", (string id) =>
{
    if (rentals.TryGetValue(id, out var rental))
    {
        return Results.Ok(rental);
    }
    else
    {
        return Results.NotFound("Rental not found");
    }
});
app.MapDelete("/api/rentals/{id}", async (string id, CapacityService.CapacityServiceClient client) =>
{
    if (!rentals.TryGetValue(id, out var rental))
    {
        return Results.NotFound("Rental not found.");
    }

    if (rental.status == "Cancelled")
    {
        return Results.Conflict("Rental has already been cancelled");
    }

    try
    {
        await client.ReleaseAsync(

            new ReleaseRequest
            {
                RentalId = id,
            },
            deadline: DateTime.UtcNow.AddSeconds(3));
            
    }
    catch (RpcException ex)
    {
        return ex.StatusCode switch
        {
            StatusCode.InvalidArgument => Results.BadRequest(ex.Status.Detail),
            StatusCode.NotFound => Results.NotFound(ex.Status.Detail),
            StatusCode.FailedPrecondition => Results.Conflict(ex.Status.Detail),
            _ => Results.Json("Credits service is unavailable", statusCode: 503)
        };
    }
    var cancelled = rental with { status = "Cancelled" };
    rentals[id] = cancelled;
    return Results.Ok(cancelled);
});
app.MapPut("/api/rentals/{id}", async (string id, RentalRequest request, CapacityService.CapacityServiceClient client) =>
{
    if (!rentals.TryGetValue(id, out var rental))
    {
        return Results.NotFound("Rental not found.");
    }
    if (rental.status == "Cancelled")
    {
        return Results.Conflict("Rental has already been cancelled");
    }
    if (request.days < 1 || request.days > 4)
    {
        return Results.UnprocessableEntity("Rental days must be between 1 and 4.");
    }
    var credits = request.quantity * request.days;
    try
    {
        await client.AdjustAsync(
            new AdjustRequest
            {
                RentalId = id,
                ResourceId = request.resourceId,
                Credits = credits
            },
            deadline: DateTime.UtcNow.AddSeconds(3));
    }
    catch (RpcException ex)
    {
        return ex.StatusCode switch
        {
            StatusCode.InvalidArgument => Results.BadRequest(ex.Status.Detail),
            StatusCode.NotFound => Results.NotFound(ex.Status.Detail),
            StatusCode.FailedPrecondition => Results.Conflict(ex.Status.Detail),
            _ => Results.Json("Credits service is unavailable", statusCode: 503)
        };
    }
    var updated = rental with
    {
        resourceId = request.resourceId,
        renter = request.renter,
        quantity = request.quantity,
        days = request.days,
        credits = credits
    };
    return Results.Ok(updated);
});
app.Run();
