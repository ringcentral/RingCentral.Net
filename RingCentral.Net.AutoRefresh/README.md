# Auto Refresh Extension

This extension will auto refresh your token every 30 minutes(customizable).

```cs
var rc = new RestClient(...);
var autoRefreshExtension = new AutoRefreshExtension(...);
await rc.InstallExtension(autoRefreshExtension);
autoRefreshExtension.Start();
```

## Client credentials

Authorize first, then install and start the extension. Its scheduled
`Refresh()` calls repeat the client-credentials grant for the current app
access token obtained through parameterless `Authorize()`.

```cs
var rc = new RestClient(clientId, clientSecret);
await rc.Authorize();

var autoRefresh = new AutoRefreshExtension(
    new AutoRefreshOptions { interval = renewalIntervalMilliseconds });
await rc.InstallExtension(autoRefresh);
autoRefresh.Start();

// Call autoRefresh.Stop() when scheduled renewal is no longer needed.
```

Set the interval in milliseconds to a value shorter than the access token lifetime.

## Disclaimer

[Token management](https://medium.com/ringcentral-developers/ringcentral-token-management-477578f00954) is a complicated
topic. There is no one-fit-all solution. This extension is an quick-and-dirty out-of-box solution to refresh your token.
It is by no means the best practice. It simply starts a background timers to refresh your token periodically. For
serious production applications, you may need better token management strategy.
