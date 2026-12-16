using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using RingCentral.Net.AutoRefresh;
using Xunit;

namespace RingCentral.Tests;

[Collection("Sequential")]
public class ClientCredentialsTest : IDisposable
{
    private readonly HttpClient _originalClient = RestClient.httpClient;
    private HttpClient _stubClient;

    [Fact]
    public async Task AuthorizeUsesClientCredentialsAndStoresAppToken()
    {
        UseStub(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/restapi/oauth/token", request.RequestUri.AbsolutePath);
            Assert.Equal("Basic YXBwLWlkOmFwcC1zZWNyZXQ=", request.Headers.Authorization?.ToString());
            Assert.Equal("application/x-www-form-urlencoded", request.Content.Headers.ContentType?.MediaType);
            Assert.Equal("grant_type=client_credentials", await request.Content.ReadAsStringAsync());
            return Token("app-token");
        });

        var rc = new RestClient("app-id", "app-secret");
        var authorized = await rc.Authorize();

        Assert.Equal("app-token", authorized.access_token);
        Assert.Same(authorized, rc.token);
    }

    [Fact]
    public async Task RefreshRepeatedlyReplacesAppTokenAndBearer()
    {
        var exchanges = 0;
        UseStub(async request =>
        {
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal($"Bearer app-token-{exchanges}", request.Headers.Authorization?.ToString());
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
            }

            Assert.Equal("grant_type=client_credentials", await request.Content.ReadAsStringAsync());
            return Token($"app-token-{++exchanges}");
        });

        var rc = new RestClient("app-id", "app-secret");
        await rc.Authorize();
        for (var i = 2; i <= 3; i++)
        {
            var renewed = await rc.Refresh();
            Assert.Equal($"app-token-{i}", renewed.access_token);
            Assert.Same(renewed, rc.token);
            await rc.Get("/test");
        }

        Assert.Equal(3, exchanges);
    }

    [Theory]
    [InlineData(null, "app-secret", "clientId")]
    [InlineData("", "app-secret", "clientId")]
    [InlineData(" ", "app-secret", "clientId")]
    [InlineData("app-id", null, "clientSecret")]
    [InlineData("app-id", "", "clientSecret")]
    [InlineData("app-id", " ", "clientSecret")]
    public async Task RejectsMissingCredentialsForAuthorizationAndRenewal(
        string clientId, string clientSecret, string parameter)
    {
        var exchanges = 0;
        UseStub(_ =>
        {
            exchanges++;
            return Task.FromResult(Token("app-token"));
        });

        var rc = new RestClient(clientId, clientSecret);
        var authorizationError = await Assert.ThrowsAsync<ArgumentException>(() => rc.Authorize());
        Assert.Equal(parameter, authorizationError.ParamName);
        Assert.Equal(0, exchanges);

        rc.clientId = "app-id";
        rc.clientSecret = "app-secret";
        var authorized = await rc.Authorize();
        rc.clientId = clientId;
        rc.clientSecret = clientSecret;
        var renewalError = await Assert.ThrowsAsync<ArgumentException>(() => rc.Refresh());
        Assert.Equal(parameter, renewalError.ParamName);
        Assert.Same(authorized, rc.token);
        Assert.Equal(1, exchanges);
    }

    [Fact]
    public async Task FailedRenewalPreservesTokenAndCanBeRetried()
    {
        var exchanges = 0;
        UseStub(async request =>
        {
            Assert.Equal("grant_type=client_credentials", await request.Content.ReadAsStringAsync());
            if (++exchanges == 2)
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("{}")
                };
            }

            return Token($"app-token-{exchanges}");
        });

        var rc = new RestClient("app-id", "app-secret");
        var authorized = await rc.Authorize();

        await Assert.ThrowsAsync<RestException>(() => rc.Refresh());
        Assert.Same(authorized, rc.token);

        var renewed = await rc.Refresh();
        Assert.Equal("app-token-3", renewed.access_token);
        Assert.Same(renewed, rc.token);
    }

    [Theory]
    [InlineData("jwt", "app-secret")]
    [InlineData("authorization-code", "app-secret")]
    [InlineData("pkce", null)]
    [InlineData("raw-client-credentials", "app-secret")]
    [InlineData("assigned", "app-secret")]
    [InlineData("explicit", "app-secret")]
    public async Task RefreshUsesExistingGrantForLegacyOrExplicitTokens(string authorization, string clientSecret)
    {
        var rc = new RestClient("app-id", clientSecret);
        UseStub(async request =>
        {
            var form = await request.Content.ReadAsStringAsync();
            if (!form.Contains("grant_type=refresh_token"))
                return Token("previous", "previous-refresh");

            var expected = authorization == "explicit" ? "explicit-refresh" : "previous-refresh";
            Assert.Contains("refresh_token=" + expected, form);
            Assert.Contains("client_id=app-id", form);
            if (authorization == "pkce")
                Assert.Null(request.Headers.Authorization);

            return Token("renewed", "new-refresh");
        });

        switch (authorization)
        {
            case "jwt":
                await rc.Authorize("test-jwt");
                break;
            case "authorization-code":
                await rc.Authorize("test-code", "https://example.test");
                break;
            case "pkce":
                await rc.Authorize(new GetTokenRequest
                    { grant_type = "authorization_code", code = "test-code", code_verifier = "verifier" });
                break;
            case "raw-client-credentials":
                await rc.Authorize(new GetTokenRequest { grant_type = "client_credentials" });
                break;
            case "assigned":
                await rc.Authorize();
                rc.token = new TokenInfo { access_token = "previous", refresh_token = "previous-refresh" };
                break;
            case "explicit":
                await rc.Authorize();
                break;
        }

        var renewed = await rc.Refresh(authorization == "explicit" ? "explicit-refresh" : null);
        Assert.Equal("renewed", renewed.access_token);
        Assert.Same(renewed, rc.token);
    }

    [Theory]
    [InlineData("assign")]
    [InlineData("authorize")]
    [InlineData("revoke")]
    public async Task LateAppRenewalDoesNotOverwriteTokenAfterSessionChanges(string operation)
    {
        var renewalStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var renewalResponse = new TaskCompletionSource<HttpResponseMessage>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var appExchanges = 0;
        UseStub(async request =>
        {
            if (request.RequestUri.AbsolutePath == "/restapi/oauth/revoke")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") };

            var form = await request.Content.ReadAsStringAsync();
            if (form == "grant_type=client_credentials")
            {
                if (++appExchanges == 1)
                    return Token("app-token");

                Assert.Equal(2, appExchanges);
                renewalStarted.SetResult();
                return await renewalResponse.Task;
            }

            return Token("other-token");
        });

        var rc = new RestClient("app-id", "app-secret");
        var original = await rc.Authorize();
        var pending = rc.Refresh();
        TokenInfo expected;
        try
        {
            await renewalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            if (operation == "assign")
            {
                expected = new TokenInfo { access_token = "replacement" };
            }
            else
            {
                if (operation == "authorize")
                    await rc.Authorize("test-jwt");
                else
                    await rc.Revoke();

                expected = original;
            }

            rc.token = expected;
        }
        finally
        {
            renewalResponse.SetResult(Token("stale-renewal"));
        }

        await pending.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(expected, rc.token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoredAppTokenUsesRefreshTokenAfterOtherAuthorizationOrRevocation(bool revoke)
    {
        UseStub(async request =>
        {
            if (request.RequestUri.AbsolutePath == "/restapi/oauth/revoke")
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("") };

            var form = await request.Content.ReadAsStringAsync();
            if (form == "grant_type=client_credentials")
                return Token("app-token");

            if (!form.Contains("grant_type=refresh_token"))
                return Token("other-token");

            Assert.Contains("refresh_token=caller-supplied-refresh", form);
            return Token("legacy-renewed");
        });

        var rc = new RestClient("app-id", "app-secret");
        var original = await rc.Authorize();
        if (revoke)
            await rc.Revoke();
        else
            await rc.Authorize("test-jwt");

        original.refresh_token = "caller-supplied-refresh";
        rc.token = original;

        var fresh = await rc.Refresh();
        Assert.Equal("legacy-renewed", fresh.access_token);
        Assert.Same(fresh, rc.token);
    }

    [Fact]
    public async Task OptInAutoRefreshRenewsAppToken()
    {
        var nextExchange = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var extension = new AutoRefreshExtension(new AutoRefreshOptions { interval = 10 });
        var exchanges = 0;
        UseStub(async request =>
        {
            var exchange = Interlocked.Increment(ref exchanges);
            if (exchange == 1)
                return Token("app-token");

            if (exchange == 2)
            {
                extension.Stop();
                nextExchange.SetResult(await request.Content.ReadAsStringAsync());
            }

            return Token("scheduled-renewal");
        });

        var rc = new RestClient("app-id", "app-secret");
        await rc.Authorize();
        await rc.InstallExtension(extension);
        try
        {
            extension.Start();
            Assert.Equal("grant_type=client_credentials", await nextExchange.Task.WaitAsync(TimeSpan.FromSeconds(5)));

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (Volatile.Read(ref rc.token).access_token != "scheduled-renewal")
                await Task.Delay(10, timeout.Token);
        }
        finally
        {
            extension.Stop();
        }
    }

    public void Dispose()
    {
        RestClient.httpClient = _originalClient;
        _stubClient?.Dispose();
    }

    private void UseStub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send)
    {
        _stubClient = new HttpClient(new StubHandler(send));
        RestClient.httpClient = _stubClient;
    }

    private static HttpResponseMessage Token(string accessToken, string refreshToken = null)
    {
        var json = refreshToken == null
            ? $"{{\"access_token\":\"{accessToken}\",\"expires_in\":3600}}"
            : $"{{\"access_token\":\"{accessToken}\",\"refresh_token\":\"{refreshToken}\",\"expires_in\":3600}}";
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return send(request);
        }
    }
}
