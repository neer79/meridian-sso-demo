using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace MeridianSso.Tests;

public sealed class SsoTests(DemoFixture fixture) : IClassFixture<DemoFixture>
{
    private readonly DemoFixture fixtureReference = fixture;
    private const string Identity = "http://localhost:5100";
    private static string App(int port) => $"http://localhost:{port}";
    private static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    private static Dictionary<string, string> HiddenFields(string html) => Regex.Matches(html, "<input[^>]+>")
        .Where(input => input.Value.Contains("type=\"hidden\""))
        .ToDictionary(input => WebUtility.HtmlDecode(Regex.Match(input.Value, "name=\"([^\"]+)\"").Groups[1].Value),
            input => WebUtility.HtmlDecode(Regex.Match(input.Value, "value=\"([^\"]*)\"").Groups[1].Value));
    private static string QueryValue(Uri uri, string key) => uri.Query.TrimStart('?').Split('&').Select(p => p.Split('=', 2))
        .Where(p => p[0] == key).Select(p => Uri.UnescapeDataString(p[1].Replace('+', ' '))).Single();

    private static async Task Login(HttpClient browser, int port, string email = "alice@meridian.example")
    {
        using var page = await browser.GetAsync(App(port) + "/account/login");
        var html = await page.Content.ReadAsStringAsync();
        Assert.Equal("/Login", page.RequestMessage!.RequestUri!.AbsolutePath);
        var result = await browser.PostAsync(page.RequestMessage.RequestUri, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = "Meridian!Demo2026", ["ReturnUrl"] = QueryValue(page.RequestMessage.RequestUri, "ReturnUrl"),
            ["__RequestVerificationToken"] = Token(html)
        }));
        var body = await result.Content.ReadAsStringAsync();
        Assert.True(result.RequestMessage!.RequestUri!.Port == port && result.RequestMessage.RequestUri.AbsolutePath == "/", body);
    }

    [Theory]
    [InlineData(5101, 5102)]
    [InlineData(5102, 5101)]
    public async Task SignInOnceWorksInBothDirections(int first, int second)
    {
        _ = fixtureReference;
        using var browser = DemoFixture.Browser();
        await Login(browser, first);
        using var other = await browser.GetAsync(App(second) + "/account/login");
        Assert.Equal(second, other.RequestMessage!.RequestUri!.Port);
        Assert.Equal("/", other.RequestMessage.RequestUri.AbsolutePath);
        var a = JsonDocument.Parse(await browser.GetStringAsync(App(first) + "/api/me"));
        var b = JsonDocument.Parse(await browser.GetStringAsync(App(second) + "/api/me"));
        Assert.Equal(a.RootElement.GetProperty("subject").GetString(), b.RootElement.GetProperty("subject").GetString());
        Assert.Equal(a.RootElement.GetProperty("issuer").GetString(), b.RootElement.GetProperty("issuer").GetString());
        Assert.NotEqual(a.RootElement.GetProperty("client").GetString(), b.RootElement.GetProperty("client").GetString());
    }

    [Fact]
    public async Task APIsRejectAnonymousRequestsAndCrossAppCookies()
    {
        using var anonymous = DemoFixture.Browser();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(App(5101) + "/api/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(App(5102) + "/api/claims")).StatusCode);
        var jar = new CookieContainer();
        using var browser = DemoFixture.Browser(jar);
        await Login(browser, 5101);
        var atlasCookie = jar.GetCookies(new Uri(App(5101)))[".Atlas.Session"]!;
        var attackJar = new CookieContainer();
        attackJar.Add(new Uri(App(5102)), new Cookie(".Beacon.Session", atlasCookie.Value));
        using var attacker = DemoFixture.Browser(attackJar);
        Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.GetAsync(App(5102) + "/api/me")).StatusCode);
    }

    [Fact]
    public async Task RecordsStayWithinUserAndCompanyBoundaries()
    {
        using var alice = DemoFixture.Browser();
        await Login(alice, 5101);
        var form = await alice.GetStringAsync(App(5101));
        var title = "Isolation test " + Guid.NewGuid().ToString("N");
        var created = await alice.PostAsync(App(5101), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Title"] = title, ["Status"] = "Planning", ["DueDate"] = "2026-12-31",
            ["OwnerSubject"] = "c2593be8-eb2d-4ab7-85a0-8994258c5d20", // Overposting must not change ownership.
            ["__RequestVerificationToken"] = Token(form)
        }));
        Assert.Contains(title, await created.Content.ReadAsStringAsync());
        await alice.GetAsync(App(5102) + "/account/login");
        Assert.DoesNotContain(title, await alice.GetStringAsync(App(5102) + "/api/claims"));
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync(App(5102) + "/api/projects")).StatusCode);
        using var bob = DemoFixture.Browser();
        await Login(bob, 5101, "bob@meridian.example");
        var bobsProjects = await bob.GetStringAsync(App(5101) + "/api/projects");
        Assert.DoesNotContain(title, bobsProjects);
        Assert.Contains("Bob", bobsProjects);
    }

    [Fact]
    public async Task FormsRejectCsrfAndClaimsValidateAmounts()
    {
        using var browser = DemoFixture.Browser();
        await Login(browser, 5102);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync(App(5102), new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Description"] = "Forged", ["Category"] = "Wellness", ["Amount"] = "10" }))).StatusCode);
        var before = await browser.GetStringAsync(App(5102) + "/api/claims");
        var form = await browser.GetStringAsync(App(5102));
        var invalid = await browser.PostAsync(App(5102), new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Description"] = "Invalid amount", ["Category"] = "Wellness", ["Amount"] = "-5",
            ["__RequestVerificationToken"] = Token(form)
        }));
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        Assert.Equal(before, await browser.GetStringAsync(App(5102) + "/api/claims"));
    }

    [Fact]
    public async Task LocalLogoutDoesNotEndOtherAppOrCentralSession()
    {
        using var browser = DemoFixture.Browser();
        await Login(browser, 5101);
        await browser.GetAsync(App(5102) + "/account/login");
        var page = await browser.GetStringAsync(App(5101) + "/Session");
        await browser.PostAsync(App(5101) + "/account/logout", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(App(5101) + "/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(App(5102) + "/api/me")).StatusCode);
        var resumed = await browser.GetAsync(App(5101) + "/account/login");
        Assert.Equal(5101, resumed.RequestMessage!.RequestUri!.Port);
    }

    [Fact]
    public async Task StaleLoginIsRejectedWithARecoveryLink()
    {
        using var browser = DemoFixture.Browser();
        var response = await browser.PostAsync(Identity + "/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Email"] = "alice@meridian.example", ["Password"] = "Meridian!Demo2026" }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Continue to Atlas", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(App(5101) + "/api/me")).StatusCode);
    }

    [Fact]
    public async Task EndingCentralSessionRequiresPasswordForNewAppSignIn()
    {
        using var browser = DemoFixture.Browser();
        await Login(browser, 5101);
        await browser.GetAsync(App(5102) + "/account/login");
        var page = await browser.GetStringAsync(App(5101) + "/Session");
        var confirmation = await browser.PostAsync(App(5101) + "/account/end-sso", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(page) }));
        Assert.Equal("/connect/endsession", confirmation.RequestMessage!.RequestUri!.AbsolutePath);
        var html = await confirmation.Content.ReadAsStringAsync();
        var signedOut = await browser.PostAsync(Identity + "/connect/endsession", new FormUrlEncodedContent(HiddenFields(html)));
        Assert.Equal(5101, signedOut.RequestMessage!.RequestUri!.Port);
        Assert.Equal("/Login", signedOut.RequestMessage.RequestUri.AbsolutePath);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync(App(5101) + "/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(App(5102) + "/api/me")).StatusCode);
        var nextLogin = await browser.GetAsync(App(5101) + "/account/login");
        Assert.Equal(5100, nextLogin.RequestMessage!.RequestUri!.Port);
        Assert.Equal("/Login", nextLogin.RequestMessage.RequestUri.AbsolutePath);
    }

    [Fact]
    public async Task IdpRejectsUnregisteredRedirectAndMissingPkce()
    {
        using var browser = DemoFixture.Browser(redirects: false);
        var invalidRedirect = await browser.GetAsync(Identity + "/connect/authorize?client_id=atlas&response_type=code&scope=openid&redirect_uri=https%3A%2F%2Fevil.example%2Fcallback&code_challenge=abc&code_challenge_method=S256");
        Assert.Equal(HttpStatusCode.BadRequest, invalidRedirect.StatusCode);
        Assert.Null(invalidRedirect.Headers.Location);
        var missingPkce = await browser.GetAsync(Identity + "/connect/authorize?client_id=atlas&response_type=code&scope=openid&redirect_uri=http%3A%2F%2Flocalhost%3A5101%2Fsignin-oidc");
        Assert.False(missingPkce.Headers.Location?.AbsolutePath == "/Login");
        var error = missingPkce.Headers.Location?.ToString() ?? await missingPkce.Content.ReadAsStringAsync();
        Assert.Contains("invalid_request", error);
    }

    [Fact]
    public async Task TokenEndpointRejectsWrongClientWrongVerifierAndCodeReplay()
    {
        var cookies = new CookieContainer();
        using var browser = DemoFixture.Browser(cookies);
        await Login(browser, 5101);
        using var protocol = DemoFixture.Browser(cookies, redirects: false);
        var verifier = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var challenge = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        async Task<string> NewCode()
        {
            var response = await protocol.GetAsync(Identity + $"/connect/authorize?client_id=atlas&response_type=code&scope=openid%20profile&redirect_uri=http%3A%2F%2Flocalhost%3A5101%2Fsignin-oidc&nonce=test-nonce&state=test-state&code_challenge={challenge}&code_challenge_method=S256");
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            return QueryValue(response.Headers.Location!, "code");
        }
        Task<HttpResponseMessage> Redeem(string code, string client, string proof) => protocol.PostAsync(Identity + "/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code", ["code"] = code, ["client_id"] = client,
            ["client_secret"] = client + "-local-demo-secret-change-before-deployment", ["redirect_uri"] = "http://localhost:5101/signin-oidc", ["code_verifier"] = proof
        }));
        var wrongClient = await Redeem(await NewCode(), "beacon", verifier);
        Assert.Equal(HttpStatusCode.BadRequest, wrongClient.StatusCode);
        var wrongProof = await Redeem(await NewCode(), "atlas", new string('x', 64));
        Assert.Equal(HttpStatusCode.BadRequest, wrongProof.StatusCode);
        var validCode = await NewCode();
        var valid = await Redeem(validCode, "atlas", verifier);
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
        Assert.Contains("id_token", await valid.Content.ReadAsStringAsync());
        var replay = await Redeem(validCode, "atlas", verifier);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        Assert.Contains("invalid_grant", await replay.Content.ReadAsStringAsync());
    }
}
