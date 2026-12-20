# HoneyDrunk.AI.Providers.Anthropic

Published since 0.3.0, this package provides text chat and streaming through the official Anthropic SDK. Since 0.5.0 it also offers web search through `IWebSearchProvider`. It supports neither embeddings nor vision or the caller's own tools.

Register `AddAnthropicModelProvider` with the host's Vault credential and models from App Configuration. See the [registration example and operational notes](https://github.com/HoneyDrunkStudios/HoneyDrunk.AI#anthropic-provider) for configuration, refusals, retries and the opt-in smoke test.
