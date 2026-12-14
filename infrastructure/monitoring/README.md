# Monitoring

The host registers ASP.NET Core health checks at `/health` and an OpenTelemetry tracer for incoming HTTP requests (`OpenTelemetry.Extensions.Hosting` and `OpenTelemetry.Instrumentation.AspNetCore`).

There is no collector, dashboard, or log shipper in this setup. Logs go to the console. Audit rows and AI token rows are in the factory database.

`OpenTelemetry.Api` is pinned to 1.15.3 because earlier 1.15 releases are in GHSA-g94r-2vxg-569j.
