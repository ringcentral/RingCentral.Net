using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RingCentral.Paths.Restapi;

namespace RingCentral
{
    public partial class RestClient : IDisposable
    {
        public const string SandboxServer = "https://platform.devtest.ringcentral.com";
        public const string ProductionServer = "https://platform.ringcentral.com";

        public static HttpClient httpClient = new HttpClient();

        private static readonly string[] BasicAuthPaths =
        {
            "/restapi/oauth/token",
            "/restapi/oauth/revoke",
            "/restapi/oauth/authorize"
        };

        public string appName = "Unknown";
        public string appVersion = "0.0.1";

        public string clientId;
        public string clientSecret;

        public Func<HttpRequestMessage, RestRequestConfig, Task<HttpResponseMessage>> extensibleRequest;

        public List<SdkExtension> sdkExtensions = new List<SdkExtension>();
        public Uri server;
        public TokenInfo token;

        private readonly object _tokenLock = new object();
        private TokenInfo _renewableClientCredentialsToken;

        private RestClient(string clientId, string clientSecret, Uri server, string appName = "Unknown",
            string appVersion = "0.0.1")
        {
            this.clientId = clientId;
            this.clientSecret = clientSecret;
            this.server = server;
            this.appName = appName;
            this.appVersion = appVersion;
            extensibleRequest = Request;
        }

        public RestClient(string clientId, string clientSecret, string server = ProductionServer,
            string appName = "Unknown",
            string appVersion = "0.0.1")
            : this(clientId, clientSecret, new Uri(server), appName, appVersion)
        {
        }

        public async void Dispose()
        {
            await Revoke();
        }

        public async Task InstallExtension(SdkExtension sdkExtension)
        {
            sdkExtensions.Add(sdkExtension);
            await sdkExtension.Install(this);
        }

        public async Task<HttpResponseMessage> Request(HttpRequestMessage httpRequestMessage,
            RestRequestConfig restRequestConfig = null)
        {
            restRequestConfig = restRequestConfig ?? RestRequestConfig.DefaultInstance;

            httpRequestMessage.Headers.Add("X-User-Agent", $"{appName}/{appVersion} RingCentral.Net/6.6.5");

            // customer headers
            foreach (var h in restRequestConfig.customHeaders)
            {
                httpRequestMessage.Headers.Remove(h.Key);
                httpRequestMessage.Headers.Add(h.Key, h.Value);
            }

            if (BasicAuthPaths.Contains(httpRequestMessage.RequestUri.AbsolutePath))
            {
                if (clientSecret != default)
                    httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Basic",
                        Convert.ToBase64String(
                            Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}")));
                // else: PKCE doesn't require a clientSecret
                // BUT: you need to provide clientId in the request body
            }
            else
            {
                httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.access_token);
            }

            var httpResponseMessage =
                await httpClient.SendAsync(httpRequestMessage, restRequestConfig.cancellationToken);
            if (!httpResponseMessage.IsSuccessStatusCode)
                throw new RestException(httpResponseMessage, httpRequestMessage);

            return httpResponseMessage;
        }

        public async Task<TokenInfo> Authorize()
        {
            var authorized = await ExchangeClientCredentials();
            lock (_tokenLock)
            {
                _renewableClientCredentialsToken = authorized;
                token = authorized;
            }

            return authorized;
        }

        private Task<TokenInfo> ExchangeClientCredentials()
        {
            if (string.IsNullOrWhiteSpace(clientId))
                throw new ArgumentException("A client ID is required for client credentials.", nameof(clientId));
            if (string.IsNullOrWhiteSpace(clientSecret))
                throw new ArgumentException("A client secret is required for client credentials.", nameof(clientSecret));

            return Restapi(null).Oauth().Token().Post(new GetTokenRequest { grant_type = "client_credentials" });
        }

        public async Task<TokenInfo> Authorize(GetTokenRequest getTokenRequest)
        {
            getTokenRequest.client_id = clientId;
            var authorized = await Restapi(null).Oauth().Token().Post(getTokenRequest);
            StoreTokenWithoutRenewal(authorized);
            return authorized;
        }

        private void StoreTokenWithoutRenewal(TokenInfo newToken)
        {
            lock (_tokenLock)
            {
                _renewableClientCredentialsToken = null;
                token = newToken;
            }
        }

        public Task<TokenInfo> Authorize(string authCode, string redirectUri)
        {
            var getTokenRequest = new GetTokenRequest
            {
                grant_type = "authorization_code",
                code = authCode,
                redirect_uri = redirectUri
            };
            return Authorize(getTokenRequest);
        }

        public Task<TokenInfo> Authorize(string jwt)
        {
            var getTokenRequest = new GetTokenRequest
            {
                grant_type = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                assertion = jwt
            };
            return Authorize(getTokenRequest);
        }

        public Task<TokenInfo> Refresh(string refreshToken = null)
        {
            TokenInfo currentToken;
            bool renewAppToken;
            lock (_tokenLock)
            {
                currentToken = token;
                renewAppToken = refreshToken == null && currentToken != null
                    && ReferenceEquals(currentToken, _renewableClientCredentialsToken);
            }

            if (renewAppToken)
                return RenewClientCredentials(currentToken);

            var tokenToRefresh = refreshToken ?? currentToken?.refresh_token;
            if (tokenToRefresh == null) throw new ArgumentNullException(nameof(tokenToRefresh));

            var getTokenRequest = new GetTokenRequest
            {
                grant_type = "refresh_token",
                refresh_token = tokenToRefresh
            };
            return Authorize(getTokenRequest);
        }

        private async Task<TokenInfo> RenewClientCredentials(TokenInfo currentToken)
        {
            var renewed = await ExchangeClientCredentials();
            lock (_tokenLock)
            {
                // Callers can assign the public token field directly, outside this lock.
                if (ReferenceEquals(currentToken, _renewableClientCredentialsToken)
                    && ReferenceEquals(Interlocked.CompareExchange(ref token, renewed, currentToken), currentToken))
                {
                    _renewableClientCredentialsToken = renewed;
                    return renewed;
                }

                return token;
            }
        }

        public async Task Revoke(string tokenToRevoke = null)
        {
            var currentToken = token;
            if (tokenToRevoke == null && currentToken == null) // nothing  to revoke
                return;
            tokenToRevoke = tokenToRevoke ?? currentToken.access_token ?? currentToken.refresh_token;
            var dict = new Dictionary<string, string>();
            dict.Add("token", tokenToRevoke);
            dict.Add("client_id", clientId); // todo: because spec doesn't allow clientId
            await Post<string>(Restapi(null).Oauth().Revoke().Path(), new FormUrlEncodedContent(dict));
            StoreTokenWithoutRenewal(null);
        }

        // bridge methods to start the call chain, like rc.Restapi().Account()
        public Paths.WellKnown.Index WellKnown()
        {
            return new Paths.WellKnown.Index(this);
        }

        public Paths.Ai.Index Ai()
        {
            return new Paths.Ai.Index(this);
        }

        public Paths.Analytics.Index Analytics()
        {
            return new Paths.Analytics.Index(this);
        }

        public Paths.Rcvideo.Index Rcvideo()
        {
            return new Paths.Rcvideo.Index(this);
        }

        public Index Restapi(string apiVersion = "v1.0")
        {
            return new Index(this, apiVersion);
        }

        public Paths.Scim.Index Scim(string version = "v2")
        {
            return new Paths.Scim.Index(this, version);
        }

        public Paths.TeamMessaging.Index TeamMessaging()
        {
            return new Paths.TeamMessaging.Index(this);
        }

        public Paths.Webinar.Index Webinar()
        {
            return new Paths.Webinar.Index(this);
        }
    }
}
