using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Claims.Tests;

/// Boots the real API in-process against a separate test database.
/// The connection string is set through an environment variable because Program.cs reads it
/// while the host is being built, and environment variables override appsettings.json.
public class ApiFactory : WebApplicationFactory<Program>
{
    public ApiFactory()
    {
        var cs = Environment.GetEnvironmentVariable("CLAIMS_TEST_CONNECTION")
                 ?? "Server=localhost;Database=ClaimsWorkbench_Tests;Trusted_Connection=True;TrustServerCertificate=True";
        Environment.SetEnvironmentVariable("ConnectionStrings__Claims", cs);
    }
}

// One shared host for all API tests: migrate and seed run once.
[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory> { }