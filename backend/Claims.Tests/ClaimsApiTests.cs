using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Claims.Api.Domain;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Claims.Tests;

[Collection("api")]
public class ClaimsApiTests(ApiFactory factory)
{
    private readonly HttpClient http = factory.CreateClient();

    // ---------- helpers ----------

    /// Inserts a claim straight into the test database so each test controls its own state.
    private async Task<int> CreateClaim(
        ClaimStatus status, ClaimPriority priority = ClaimPriority.Medium,
        DateTime? sla = null, string? claimNumber = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ClaimsDbContext>();
        var now = DateTime.UtcNow;

        var adjuster = await db.Adjusters.FirstOrDefaultAsync(a => a.Email == "tests@protectyou.example")
                       ?? new Adjuster { Name = "Test Adjuster", Email = "tests@protectyou.example" };

        var claim = new Claim
        {
            ClaimNumber = claimNumber ?? ($"T-{Guid.NewGuid():N}")[..20],
            Policy = new Policy
            {
                PolicyNumber = ($"P-{Guid.NewGuid():N}")[..20],
                Type = ClaimType.Motor, Market = Market.UnitedKingdom,
                CoverageLimit = 50000m, Currency = "GBP",
            },
            Claimant = new Claimant { Name = "Test Claimant", Email = "claimant@mail.example", Phone = "000" },
            Adjuster = adjuster,
            Type = ClaimType.Motor,
            Status = status,
            Priority = priority,
            LossDate = now.AddDays(-3),
            ReportedDate = now.AddDays(-2),
            SlaDueDate = sla ?? now.AddDays(5),
            Description = "Integration test claim",
            ReserveAmount = 10000m,
            PaidAmount = 0m,
            Currency = "GBP",
        };
        db.Claims.Add(claim);
        await db.SaveChangesAsync();
        return claim.Id;
    }

    private static async Task<JsonElement> ReadJson(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private async Task<(JsonElement Body, string ETag)> GetClaim(int id)
    {
        var r = await http.GetAsync($"/api/claims/{id}");
        r.EnsureSuccessStatusCode();
        return (await ReadJson(r), r.Headers.GetValues("ETag").Single());
    }

    private Task<HttpResponseMessage> PatchStatus(int id, string status, string? etag)
    {
        var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/claims/{id}/status")
        {
            Content = JsonContent.Create(new { status }),
        };
        if (etag is not null) req.Headers.TryAddWithoutValidation("If-Match", etag);
        return http.SendAsync(req);
    }

    private async Task<JsonElement> WaitForMessage(int claimId, int messageId, string status, int seconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            var (body, _) = await GetClaim(claimId);
            var msg = body.GetProperty("repairerMessages").EnumerateArray()
                .First(m => m.GetProperty("id").GetInt32() == messageId);
            var current = msg.GetProperty("status").GetString();
            if (current == status) return msg;
            if (DateTime.UtcNow > deadline)
                Assert.Fail($"Message {messageId} did not reach {status}; last status was {current}.");
            await Task.Delay(500);
        }
    }

    // ---------- list ----------

    [Fact]
    public async Task List_returns_a_page_with_total_count()
    {
        var r = await http.GetAsync("/api/claims?pageSize=5");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var body = await ReadJson(r);
        Assert.Equal(5, body.GetProperty("items").GetArrayLength());
        Assert.True(body.GetProperty("totalCount").GetInt32() >= 30);
    }

    [Fact]
    public async Task List_rejects_page_size_over_the_cap_with_problem_details()
    {
        var r = await http.GetAsync("/api/claims?pageSize=500");
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Default_sort_is_triage_order_open_overdue_first_then_open_then_finished()
    {
        var prefix = ($"TRI{Guid.NewGuid():N}")[..12];
        var now = DateTime.UtcNow;

        // Deliberately created in the "wrong" order.
        await CreateClaim(ClaimStatus.Closed, ClaimPriority.Critical, now.AddDays(-2), $"{prefix}-A");
        await CreateClaim(ClaimStatus.UnderReview, ClaimPriority.Low, now.AddDays(3), $"{prefix}-B");
        await CreateClaim(ClaimStatus.UnderReview, ClaimPriority.High, now.AddDays(-2), $"{prefix}-C");

        var r = await http.GetAsync($"/api/claims?search={prefix}");
        var body = await ReadJson(r);
        var order = body.GetProperty("items").EnumerateArray()
            .Select(i => i.GetProperty("claimNumber").GetString()).ToArray();

        // C is open and overdue, B is open, A is closed even though it is Critical.
        Assert.Equal(new[] { $"{prefix}-C", $"{prefix}-B", $"{prefix}-A" }, order);
    }

    // ---------- detail ----------

    [Fact]
    public async Task Detail_returns_etag_matching_version_and_allowed_transitions()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (body, etag) = await GetClaim(id);

        Assert.Equal($"\"{body.GetProperty("version").GetString()}\"", etag);
        var allowed = body.GetProperty("allowedTransitions").EnumerateArray().Select(e => e.GetString());
        Assert.Equal(new[] { "UnderReview" }, allowed);
    }

    [Fact]
    public async Task Unknown_claim_returns_404_problem_details()
    {
        var r = await http.GetAsync("/api/claims/999999");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal("application/problem+json", r.Content.Headers.ContentType?.MediaType);
    }

    // ---------- status transitions and concurrency ----------

    [Fact]
    public async Task Status_change_without_if_match_returns_428()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var r = await PatchStatus(id, "UnderReview", etag: null);
        Assert.Equal((HttpStatusCode)428, r.StatusCode);
    }

    [Fact]
    public async Task Valid_status_change_succeeds_changes_version_and_writes_timeline_event()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (before, etag) = await GetClaim(id);

        var r = await PatchStatus(id, "UnderReview", etag);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var result = await ReadJson(r);
        Assert.Equal("UnderReview", result.GetProperty("status").GetString());
        Assert.NotEqual(before.GetProperty("version").GetString(), result.GetProperty("version").GetString());

        var (after, _) = await GetClaim(id);
        Assert.Contains(after.GetProperty("events").EnumerateArray(),
            e => e.GetProperty("text").GetString()!.Contains("from New to UnderReview"));
    }

    [Fact]
    public async Task Stale_version_returns_409()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (_, staleEtag) = await GetClaim(id);

        Assert.Equal(HttpStatusCode.OK, (await PatchStatus(id, "UnderReview", staleEtag)).StatusCode);

        // Same ETag again: someone else already changed the claim.
        var r = await PatchStatus(id, "UnderReview", staleEtag);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }

    [Fact]
    public async Task Two_simultaneous_changes_with_the_same_version_one_wins_one_gets_409()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (_, etag) = await GetClaim(id);

        var results = await Task.WhenAll(
            PatchStatus(id, "UnderReview", etag),
            PatchStatus(id, "UnderReview", etag));

        var codes = results.Select(x => (int)x.StatusCode).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { 200, 409 }, codes);
    }

    [Fact]
    public async Task Invalid_transition_returns_422_with_allowed_transitions()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (_, etag) = await GetClaim(id);

        var r = await PatchStatus(id, "Approved", etag);
        Assert.Equal((HttpStatusCode)422, r.StatusCode);

        var body = await ReadJson(r);
        Assert.Contains(body.GetProperty("allowedTransitions").EnumerateArray(),
            e => e.GetString() == "UnderReview");
    }

    [Fact]
    public async Task Unknown_status_value_returns_400()
    {
        var id = await CreateClaim(ClaimStatus.New);
        var (_, etag) = await GetClaim(id);
        var r = await PatchStatus(id, "Bogus", etag);
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ---------- notes ----------

    [Fact]
    public async Task Note_is_added_to_the_timeline_and_empty_note_is_rejected()
    {
        var id = await CreateClaim(ClaimStatus.UnderReview);

        var ok = await http.PostAsJsonAsync($"/api/claims/{id}/notes", new { text = "Called claimant" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var (body, _) = await GetClaim(id);
        Assert.Contains(body.GetProperty("events").EnumerateArray(),
            e => e.GetProperty("text").GetString() == "Called claimant");

        var empty = await http.PostAsJsonAsync($"/api/claims/{id}/notes", new { text = "" });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    // ---------- documents ----------

    [Fact]
    public async Task Document_upload_round_trips_and_disallowed_type_is_rejected()
    {
        var id = await CreateClaim(ClaimStatus.UnderReview);
        var bytes = "%PDF-1.4 integration test"u8.ToArray();

        using var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new("application/pdf");
        form.Add(part, "file", "report.pdf");

        var up = await http.PostAsync($"/api/claims/{id}/documents", form);
        Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        var docId = (await ReadJson(up)).GetProperty("id").GetInt32();

        var down = await http.GetAsync($"/api/claims/{id}/documents/{docId}");
        Assert.Equal(HttpStatusCode.OK, down.StatusCode);
        Assert.Equal(bytes, await down.Content.ReadAsByteArrayAsync());

        var removed = await http.DeleteAsync($"/api/claims/{id}/documents/{docId}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/claims/{id}/documents/{docId}")).StatusCode);

        using var bad = new MultipartFormDataContent();
        var exe = new ByteArrayContent(new byte[] { 1, 2, 3 });
        exe.Headers.ContentType = new("application/octet-stream");
        bad.Add(exe, "file", "malware.exe");
        var rejected = await http.PostAsync($"/api/claims/{id}/documents", bad);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, rejected.StatusCode);
    }

    // ---------- repairer messaging (async) ----------

    [Fact]
    public async Task Repairer_message_is_accepted_then_delivered_and_a_sent_message_cannot_be_retried()
    {
        var id = await CreateClaim(ClaimStatus.UnderReview);

        var r = await http.PostAsJsonAsync($"/api/claims/{id}/repairer-messages",
            new { repairerName = "AutoFix", body = "Please inspect" });
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);

        var accepted = await ReadJson(r);
        Assert.Equal("Pending", accepted.GetProperty("status").GetString());
        var messageId = accepted.GetProperty("id").GetInt32();

        await WaitForMessage(id, messageId, "Sent", seconds: 15);

        var retry = await http.PostAsync($"/api/claims/{id}/repairer-messages/{messageId}/retry", null);
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
    }

    [Fact]
    public async Task Repairer_message_to_a_failing_partner_ends_Failed_after_three_attempts_and_can_be_retried()
    {
        var id = await CreateClaim(ClaimStatus.UnderReview);

        var r = await http.PostAsJsonAsync($"/api/claims/{id}/repairer-messages",
            new { repairerName = "AutoFix", body = "Please inspect [fail]" });
        Assert.Equal(HttpStatusCode.Accepted, r.StatusCode);
        var messageId = (await ReadJson(r)).GetProperty("id").GetInt32();

        var failed = await WaitForMessage(id, messageId, "Failed", seconds: 30);
        Assert.Equal(3, failed.GetProperty("attempts").GetInt32());
        Assert.False(string.IsNullOrEmpty(failed.GetProperty("lastError").GetString()));

        var retry = await http.PostAsync($"/api/claims/{id}/repairer-messages/{messageId}/retry", null);
        Assert.Equal(HttpStatusCode.Accepted, retry.StatusCode);
    }

    // ---------- dashboard and health ----------

    [Fact]
    public async Task Dashboard_summary_lists_every_status_and_groups_exposure_by_currency()
    {
        await CreateClaim(ClaimStatus.UnderReview);

        var r = await http.GetAsync("/api/dashboard/summary");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var body = await ReadJson(r);
        Assert.Equal(Enum.GetValues<ClaimStatus>().Length, body.GetProperty("byStatus").GetArrayLength());
        Assert.True(body.GetProperty("openClaims").GetInt32() > 0);
        Assert.Contains(body.GetProperty("exposureByCurrency").EnumerateArray(),
            e => e.GetProperty("currency").GetString() == "GBP");
    }

    [Fact]
    public async Task Health_endpoint_reports_healthy()
    {
        var r = await http.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("Healthy", await r.Content.ReadAsStringAsync());
    }
}
