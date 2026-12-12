using System.Text.Json.Serialization;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using System.Threading.Channels;
using Claims.Api.Infrastructure.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddDbContext<ClaimsDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Claims")));

builder.Services.AddSingleton(Channel.CreateUnbounded<int>());
builder.Services.AddSingleton<IRepairerGateway, SimulatedRepairerGateway>();
builder.Services.AddHostedService<RepairerMessageWorker>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Apply migrations and seed on startup so a reviewer needs no manual DB steps.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
}

app.MapControllers();
app.Run();

// Needed so integration tests can use WebApplicationFactory<Program>.
public partial class Program { }