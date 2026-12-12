using System.Text.Json.Serialization;
using System.Threading.Channels;
using Claims.Api.Infrastructure.Health;
using Claims.Api.Infrastructure.Messaging;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddDbContext<ClaimsDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Claims")));

builder.Services.AddSingleton(Channel.CreateUnbounded<int>());
builder.Services.AddSingleton<IRepairerGateway, SimulatedRepairerGateway>();
builder.Services.AddHostedService<RepairerMessageWorker>();

// One error shape for everything: RFC 7807 ProblemDetails with a trace id for support.
builder.Services.AddProblemDetails(o =>
    o.CustomizeProblemDetails = ctx =>
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier);

// The browser can only read ETag (needed for If-Match) if the server exposes it.
builder.Services.AddCors(o => o.AddPolicy("frontend", p => p
    .WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders("ETag", "Content-Disposition")));

builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

var app = builder.Build();

app.UseExceptionHandler();   // unhandled exceptions become 500 ProblemDetails, no stack trace
app.UseStatusCodePages();    // bodiless 404s etc. also become ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapGet("/", () => Results.Redirect("/scalar/v1"));
}

// Apply migrations and seed on startup so a reviewer needs no manual DB steps.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.UseCors("frontend");
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();

// Needed so integration tests can use WebApplicationFactory<Program>.
public partial class Program { }