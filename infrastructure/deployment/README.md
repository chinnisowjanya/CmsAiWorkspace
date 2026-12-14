# Deployment

This folder is intentionally not a production pipeline.

The factory must not deploy a generated Single Window, and it must not deploy itself onto a government environment. A person builds with `scripts/build.ps1` and runs locally with `scripts/run-platform.ps1`.

GitHub Actions in `.github/workflows/factory-ci.yml` restores, builds, and tests the factory solution on Ubuntu with the .NET 10 SDK. It does not publish a site.
