# RingCentral.Tests

## Setup

Install the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0), version 11.0.101 or
a later stable .NET 11 SDK. The test project targets `net11.0`.

Set the following environment variables with your RingCentral test credentials:

```
export RINGCENTRAL_SERVER_URL=https://platform.ringcentral.com
export RINGCENTRAL_CLIENT_ID=
export RINGCENTRAL_CLIENT_SECRET=
export RINGCENTRAL_JWT_TOKEN=
export RINGCENTRAL_SENDER=
export RINGCENTRAL_RECEIVER=
```

From the repository root, run:

```sh
dotnet test RingCentral.Net.sln
```

Use VSTest to run the suite. The xUnit v3 runner configuration disables parallel execution.
Follow the [coverage instructions](../README.md#code-coverage)
to collect Cobertura data and generate a report.
