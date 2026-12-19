# Changelog

## [0.4.0] - 2026-12-19

### Added

- `HoneyDrunk.AI.Providers.OpenAI` serves text chat, streaming and embeddings through the official `OpenAI` 2.15.0 SDK. Register it with `AddOpenAIModelProvider`.
- The host supplies models, limits, capabilities and rates from App Configuration and credentials from Vault. Startup validation rejects incomplete settings.
- OpenAI records usage and estimated cost in the runtime ledger and emits metadata through Kernel telemetry. Typed failures omit provider bodies. Embedding batches are checked before dispatch and returned in input order.

## [0.2.2] - 2026-11-05

### Changed

- Refresh NuGet dependencies and adopt upstream package releases in dependency order. Preserve target frameworks and public contracts.

| Dependency | Previous | Updated |
| --- | --- | --- |
| HoneyDrunk.Kernel | 0.8.1 | 0.8.2 |
| HoneyDrunk.Standards | 0.3.0 | 0.4.3 |
| HoneyDrunk.Standards.Tests | 0.3.0 | 0.4.3 |
| HoneyDrunk.Vault | 0.8.1 | 0.8.2 |
| Microsoft.Extensions.DependencyInjection.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Hosting.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Logging.Abstractions | 10.0.12 | 10.0.14 |
| Microsoft.Extensions.Options.ConfigurationExtensions | 10.0.12 | 10.0.14 |

## Earlier maintenance

### Changed

- Refreshed HoneyDrunk.Standards to 0.2.9 for ADR-0047 testing/tooling alignment.

## [0.1.0]

- Introduced `HoneyDrunk.AI.Providers.OpenAI` for the ADR-0016 HoneyDrunk.AI scaffold.
