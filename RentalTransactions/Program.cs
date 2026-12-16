using Grpc.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using RentalCredits.Grpc;
using RentalTransactions.Models;
using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using RentalTransactions.Soap;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RentalTransactions.WebSockets;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile(
    Path.Combine(AppContext.BaseDirectory, "assignment-config.json"),
    optional: false,
    reloadOnChange: false);

builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    options.AddSchemaTransformer((schema, context, cancellationToken) =>
    {
        var type = context.JsonTypeInfo.Type;

        if (type == typeof(RentalRequest))
        {
            schema.Example = new JsonObject
            {
                ["resourceId"] = "4359-R1",
                ["renter"] = "Ahmed",
                ["quantity"] = 5,
                ["days"] = 3
            };
        }
        else if (type == typeof(Rental))
        {
            schema.Example = new JsonObject
            {
                ["id"] = "bfb7cc5b-11a8-4719-8665-132339e920a4",
                ["resourceId"] = "4359-R1",
                ["renter"] = "Ahmed",
                ["quantity"] = 5,
                ["days"] = 3,
                ["credits"] = 15,
                ["status"] = "Active"
            };
        }

        return Task.CompletedTask;
    });
});
builder.Services.AddGrpcClient<CapacityService.CapacityServiceClient>(options =>
{
    options.Address = new Uri(builder.Configuration["CapacityUrl"] ?? "http://localhost:5001");
});

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();
builder.Services.AddTransient<AvailabilityService>();

builder.Services.AddSingleton<RentalTransactions.WebSockets.Notifier>();

var secret = Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrEmpty(secret) || secret.Length < 32)
    throw new InvalidOperationException("Set JWT_SECRET to at least 32 characters.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidateIssuer = true,
            ValidIssuer = "rental-auth",
            ValidateAudience = true,
            ValidAudience = "rental-api",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseServiceModel(soap =>
{
    soap.AddService<AvailabilityService>();
    soap.AddServiceEndpoint<AvailabilityService, IAvailabilityService>(new BasicHttpBinding(), "/soap");
    app.Services.GetRequiredService<ServiceMetadataBehavior>().HttpGetEnabled = true;
});

app.MapOpenApi();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/openapi/v1.json", "Rental API");
});

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

var rentals = new ConcurrentDictionary<string, Rental>();

IResult? Validate(RentalRequest request)
{
    if (string.IsNullOrWhiteSpace(request.resourceId))
        return Results.BadRequest("resourceId is required.");

    if (request.renter == "")
    {
        return Results.BadRequest("Renter can'y be empty");
    }
    if (request.quantity < 1)
    {
        return Results.BadRequest("Quntity can't be less than 1");
    }
    if (request.days < 1 || request.days > 4)
    {
        return Results.UnprocessableEntity("Rental days must be between 1 and 4.");
    }
    return null;   // null means "nothing wrong"
}

app.MapPost("/api/rentals", async (RentalRequest request, CapacityService.CapacityServiceClient client, Notifier notifier) =>
{
    var error = Validate(request);
    if (error is not null) return error;

    var credits = request.quantity * request.days;

    var id = Guid.NewGuid().ToString();
    CreditsReply reply;
    try
    {
        reply = await client.ReserveAsync(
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
    await notifier.Publish(id, rental.resourceId, "created", reply.Remaining);

     return Results.Created($"/api/rentals/{id}", rental);
})
.Produces<Rental>(StatusCodes.Status201Created)
.RequireAuthorization();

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
})
.Produces<Rental>(StatusCodes.Status200OK)
.RequireAuthorization();
app.MapDelete("/api/rentals/{id}", async (string id, CapacityService.CapacityServiceClient client, Notifier notifier) =>
{
    if (!rentals.TryGetValue(id, out var rental))
    {
        return Results.NotFound("Rental not found.");
    }

    if (rental.status == "Cancelled")
    {

        return Results.Conflict("Rental has already been cancelled");
    }

    CreditsReply reply;
    try
    {
        reply = await client.ReleaseAsync(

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
    await notifier.Publish(id, cancelled.resourceId, "cancelled", reply.Remaining);
    return Results.Ok(cancelled);
})
.Produces<Rental>(StatusCodes.Status200OK)
.RequireAuthorization(policy => policy.RequireRole("admin"));
app.MapPut("/api/rentals/{id}", async (string id, RentalRequest request, CapacityService.CapacityServiceClient client, Notifier notifier) =>
{
    if (!rentals.TryGetValue(id, out var rental))
    {
        return Results.NotFound("Rental not found.");
    }
    if (rental.status == "Cancelled")
    {
        return Results.Conflict("Rental has already been cancelled");
    }

    var error = Validate(request);
    if (error is not null) return error;

    var credits = request.quantity * request.days;
    CreditsReply reply;
    try
    {
        reply = await client.AdjustAsync(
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
    await notifier.Publish(id, updated.resourceId, "updated", reply.Remaining);
    if (rental.resourceId != updated.resourceId)
    {
        try
        {
            var old = await client.GetRemainingAsync(
                new GetRemainingRequest { ResourceId = rental.resourceId },
                deadline: DateTime.UtcNow.AddSeconds(3));
            await notifier.Publish(id, rental.resourceId, "updated", old.Remaining);
        }
        catch (RpcException)
        {
            // the update already succeeded, so a missed notification shouldn't fail it
        }
    }
    return Results.Ok(updated);
})

.Produces<Rental>(StatusCodes.Status200OK)
.RequireAuthorization(policy => policy.RequireRole("admin"));
app.MapPost("/api/reset", async (CapacityService.CapacityServiceClient client) =>
{
    try
    {
        await client.ResetAsync(new ResetRequest(), deadline: DateTime.UtcNow.AddSeconds(3));
    }
    catch (RpcException)
    {
        return Results.Json("Credits service is unavailable", statusCode: 503);
    }

    rentals.Clear();
    return Results.NoContent();
})
.RequireAuthorization(policy => policy.RequireRole("admin"));

app.UseWebSockets();

app.Map("/ws", async (HttpContext context, Notifier notifier, CapacityService.CapacityServiceClient client) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    var buffer = new byte[4096];

    try
    {
        while (socket.State == WebSocketState.Open)
        {
            // wait here until the client says something
            var result = await socket.ReceiveAsync(buffer, context.RequestAborted);
            if (result.MessageType == WebSocketMessageType.Close) break;

            string? resourceId = null;
            try
            {
                using var json = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, result.Count));
                resourceId = json.RootElement.GetProperty("resourceId").GetString();
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException) { }

            if (string.IsNullOrWhiteSpace(resourceId))
            {
                await notifier.Send(socket, new { type = "error", message = "Send JSON with a resourceId" });
                continue;
            }

            try
            {
                await client.GetRemainingAsync(new GetRemainingRequest { ResourceId = resourceId },
                    deadline: DateTime.UtcNow.AddSeconds(3));
            }
            catch (RpcException ex)
            {
                var message = ex.StatusCode == StatusCode.NotFound ? "Invalid resource ID" : "Credits service is unavailable";
                await notifier.Send(socket, new { type = "error", message });
                continue;
            }

            notifier.Subscribe(socket, resourceId);
            await notifier.Send(socket, new { type = "ack", resourceId });
        }
    }
    catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
    finally
    {
        notifier.Remove(socket);
    }
})
.RequireAuthorization();

app.Run();
