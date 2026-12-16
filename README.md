# RingCentral.Net

[![Build Status](https://github.com/ringcentral/RingCentral.Net/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/ringcentral/RingCentral.Net/actions/workflows/ci.yml)
[![Code Document](https://img.shields.io/badge/csharpdoc-reference-blue?branch=main&service=github)](https://ringcentral.github.io/RingCentral.Net/html/annotated.html)

## Getting help and support

If you are having difficulty using this SDK, or working with the RingCentral
API, please visit our
[developer community forums](https://community.ringcentral.com/spaces/144/) for
help and to get quick answers to your questions. If you wish to contact the
RingCentral Developer Support team directly, please
[submit a help ticket](https://developers.ringcentral.com/support/create-case)
from our developer website.

## Additional resources

- [RingCentral API Reference](https://developer.ringcentral.com/api-docs/latest/index.html) -
  an interactive reference for the RingCentral API that allows developers to
  make API calls with no code.
- [Document](https://ringcentral.github.io/RingCentral.Net/html/annotated.html) -
  an interactive reference for the SDK code documentation.

## Installation

Packages are
[available on NuGet](https://www.nuget.org/packages?q=ringcentral.net). You can
install them just like you install any other NuGet packages.

This package is compatible with
[.NET Standard 2.0](https://learn.microsoft.com/en-us/dotnet/standard/net-standard?tabs=net-standard-2-0),
which means, it is compatible with all modern .NET platforms including .NET
Core, .NET Framework, and Mono.

## Client-credentials authorization

For an app enabled for the OAuth client-credentials grant, pass its client ID
and secret to `RestClient` and call the parameterless `Authorize()`.

```cs
var rc = new RestClient(clientId, clientSecret);
await rc.Authorize();
await rc.Refresh(); // Obtain a fresh app access token when needed.
```

For an app token obtained through this overload, `Refresh()` repeats the
client-credentials grant. To renew on a schedule, start the
[auto-refresh extension](./RingCentral.Net.AutoRefresh#client-credentials)
after authorization and configure an interval shorter than the access token lifetime.

## Extensions

Since version 5.0.0, this project has been changed to an extension-based
architecture.

- [RingCentral.Net](./RingCentral.Net) provides core features.

You need to install extensions if you need extra features:

- [RingCentral.Net.WebSocket](./RingCentral.Net.WebSocket) provides you with
  WebSocket support. You can subscribe to events.
- [RingCentral.Net.AuthorizeUri](./RingCentral.Net.AuthorizeUri) provides
  utility methods to build URI for OAuth authorization purposes.
- [RingCentral.Net.AutoRefresh](./RingCentral.Net.AutoRefresh) auto-refreshes
  your token.
- [RingCentral.Net.Debug](./RingCentral.Net.Debug) prints all HTTP traffic to
  the console.
- [RingCentral.Net.Events](./RingCentral.Net.Events) provides you with events
  about HTTP requests.
- [RingCentral.Net.RateLimit](./RingCentral.Net.RateLimit) automatically handles
  the rate limit for you.
- [RingCentral.Net.Retry](./RingCentral.Net.Retry) allows you to retry a REST
  request if there is `RestException`.

## Code samples

You can find [sample code for all the endpoints](./RingCentral.Net/samples.md).

There is also lots of useful code for your reference in our
[test cases](./RingCentral.Tests).

## Logging

The SDK takes advantage of
[System](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.trace?view=net-6.0)
.Diagnostics.Trace](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.trace?view=net-6.0)
to provide logs.

To enable logging, you need to either add `#define TRACE` to your source or
specify the option `/d:TRACE` when compiling.

To specify an output channel, you need to specify a listener:

```cs
Trace.Listeners.Add(new TextWriterTraceListener(Console.Out));
```

Code about will print logs to the console. For more detail please refer to
[Trace.Listeners Property](https://docs.microsoft.com/en-us/dotnet/api/system.diagnostics.trace.listeners?view=net-6.0).

[Demo project](https://github.com/tylerlong/rc-logging-demo-csharp).

## C# `using` statement

Please note that if you use the `using` statement to initialize a `RestClient`:

```cs
using (var rc = new RestClient("clientID", "clientSecret", "serverURL"))
{
    await rc.Authorize("username", "extension", "password");
    ...
}
```

`rc.Dispose()` will be automatically invoked after the code block above and the
**token will be revoked**.

If you want to retain the token, do NOT use `using` and do not `rc.Revoke()`.

## Binary content downloading

Some [sample code](./RingCentral.Net/samples.md) for binary content downloading
may not work.

Because RingCentral is gradually migrating binary content to CDN such as
`media.ringcentral.com`.

For example, to download the attachment of a fax:

```cs
// `message` is the fax message object
var content = await rc.Get<byte[]>(message.attachments[0].uri);
```

The following does **NOT** work:

```cs
// `message` is the fax message object
var content = await rc.Restapi().Account().Extension().MessageStore(message.id).Content(message.attachments[0].id).Get();
```

### Rule of thumb

But not all binary content has been migrated to CDN. If the resource to download
provides you with a CDN URI, use that CDN URI. If there is no CDN URI provided,
construct the URI as the [sample code](./samples.md) shows.

## How to access headers

By default, the SDK doesn't return headers:

```cs
var extInfo = await rc.Restapi().Account("~").Extension("~").Get();
```

If you need headers:

```cs
var httpResponseMessage = await rc.Get(rc.Restapi().Account("~").Extension("~").Path(true));
var headers = httpResponseMessage.Headers;
var responseBodyStr = await httpResponseMessage.Content.ReadAsStringAsync();
var extInfo = JsonConvert.DeserializeObject<GetExtensionInfoResponse>(responseBodyStr);
```

## Batch requests

Please refer to:

- [./RingCentral.Tests/BatchGetTest.cs](./RingCentral.Tests/BatchGetTest.cs)
- [./RingCentral.Tests/BatchApiTest.cs](./RingCentral.Tests/BatchApiTest.cs)

What are the difference between the two test files? Both work, it's just
personal preferences to choose which one to use.

`BatchGetTest.cs` handles "Multipart/Mixed" response data for you.
`BatchApiTest.cs` shows you how to handle
"application/vnd.ringcentral.multipart+json".

## Release Notes

### 6.6.5

Release with `RingCentral.Net.Retry` 1.0.2 and `RingCentral.Net.RateLimit` 1.0.3 to fix retry
allowances leaking between requests. Each new SDK request now has an independent counter, including
authorization requests and concurrent calls sharing a configuration.

Upgrade these packages together: the older Retry implementation accesses the removed
`RestRequestConfig.retriesAttempted` field and is incompatible with core 6.6.5. Applications that
accessed the field must remove those references and rebuild. Retry callbacks still receive the
zero-based retry count. The RateLimit update requires the fixed Retry package; it does not change
backoff, `Retry-After`, or proactive throttling behavior.

The libraries still target .NET Standard 2.0. .NET 10 is the development and test toolchain.

### 6.0.0

We have renamed all "glip" to "team-messaging". For example:

```cs
rc.Restapi().Glip().Chats().List();
```

Becomes:

```cs
rc.TeamMessaging().Chats().List();
```

## For maintainers

### Release

Update `PackageVersion` and release notes for each changed package. When releasing core, also
update its user-agent version in `RingCentral.Net/RestClient.cs`. Check generated package
dependencies, especially when releasing core and extensions together.

Use the .NET 11 SDK to build, run the full test suite, and pack the solution in Release configuration.
Set up the [test credentials](RingCentral.Tests/README.md#setup) before running the suite.

```sh
dotnet build RingCentral.Net.sln --configuration Release
dotnet test RingCentral.Net.sln --configuration Release --no-build
dotnet pack RingCentral.Net.sln --configuration Release --no-build --output ./output
```

Inspect the packages and verify installation in an isolated consumer project before publishing.

Commit the reviewed changes and push an annotated version tag (for example, `6.6.5`). The
`Release` GitHub Actions workflow runs the full tests, then builds and publishes NuGet packages
using the `prod` environment. It packs all package projects; unchanged published versions are
skipped with `--skip-duplicate`. Verify each intended package and its dependency metadata on
NuGet after the workflow succeeds. A tag push is the publication trigger, so do not also publish
the same release manually.

## Todo

- Add batch get to auto-generated sample code
- Add icons to NuGet packages

## Development Notes

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), version 11.0.101 or
a later stable .NET 11 SDK. The test project targets .NET 11, and the published libraries target
.NET Standard 2.0.

I tried to migrate from Newtonsoft.Json to System.Text.Json, but it's not easy.
Especially System.Text.Json doesn't automatically convert string to number. It
doesn't even automatically convert double to int64. Considering the complexity
and benefits of the migration, I decided to keep using Newtonsoft.Json for now.
Ref:
https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/migrate-from-newtonsoft

## Run tests

Set up the [test credentials](RingCentral.Tests/README.md#setup) and run the suite from the repository root.
The suite uses VSTest for execution and coverage. The xUnit v3 runner configuration disables parallel execution.

```
dotnet test RingCentral.Net.sln
```

### Run a specific test

```
dotnet test --filter "FullyQualifiedName=RingCentral.Tests.CallLogTest.FilterByPhoneNumber"
```

## Code coverage

Install the following globally if you haven't done so:

```
dotnet tool install -g dotnet-reportgenerator-globaltool
```

### Collect code coverage data

Run these commands from the repository root. The temporary results directory keeps each
run's coverage separate.

```sh
coverage_results=$(mktemp -d "${TMPDIR:-/tmp}/ringcentral-coverage.XXXXXX")
dotnet test RingCentral.Net.sln --collect:"XPlat Code Coverage" --results-directory "$coverage_results"
```

### Generate report

Run this in the same shell to generate an HTML summary with the CI settings.

```sh
"$HOME/.dotnet/tools/reportgenerator" "-reports:$coverage_results/*/coverage.cobertura.xml" \
  "-targetdir:$coverage_results/coverage-report" \
  "-filters:-:RingCentral.Net/Definitions/*" \
  "-filters:-:RingCentral.Net/Paths/*" \
  -reporttypes:HtmlSummary
```

Open `$coverage_results/coverage-report/summary.html` in a browser.

## Format code

```
dotnet format RingCentral.Net.sln
```
