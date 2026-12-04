using Bookings.Api.Endpoints;
using Bookings.Api.Errors;
using Bookings.Api.Extensions;
using Bookings.Api.HealthChecks;
using Bookings.Application;
using Bookings.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApi(builder.Configuration);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseCorrelationId();
app.UseExceptionHandler();
app.UseStatusCodePages(context => ProblemResponses.WriteUnhandledStatusAsync(context.HttpContext));
app.UseCors();

if (app.Environment.IsDevelopment())
{
    await app.Services.MigrateBookingsDatabaseAsync();
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapBookingEndpoints();
app.MapHealthChecks("/health", new HealthCheckOptions { ResponseWriter = HealthResponseWriter.WriteAsync });

app.Run();

public partial class Program { }
