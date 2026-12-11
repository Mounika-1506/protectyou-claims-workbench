using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Claims.Api.Infrastructure.Persistence;

public class ClaimsDbContextFactory : IDesignTimeDbContextFactory<ClaimsDbContext>
{
    public ClaimsDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json")
            .AddEnvironmentVariables()
            .Build();

        var cs = config.GetConnectionString("Claims")
                 ?? throw new InvalidOperationException("Connection string 'Claims' not found.");

        var options = new DbContextOptionsBuilder<ClaimsDbContext>().UseSqlServer(cs).Options;
        return new ClaimsDbContext(options);
    }
}