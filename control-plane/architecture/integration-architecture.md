# Integration architecture

The factory calls only these external systems, and only when configured:

- OpenAI `POST {BaseUrl}/chat/completions` (default model `gpt-4o-mini`).
- Anthropic `POST {BaseUrl}/messages` with header `anthropic-version: 2023-06-01` (default model `claude-3-5-haiku-latest`).

Both are hand-written HTTP. No vendor SDK is referenced. The default provider is Mock, which does not open a socket.

The factory does not call NSWS, Razorpay, Cashfree, APOnline, DigiLocker, Entity Locker, or a state SMTP server. Those clients exist inside the reference applications and are catalogue entries.

MCP is `POST /mcp` on the same host: `initialize`, `tools/list`, `tools/call`, `ping`. `run_build` and `run_tests` invoke `dotnet` with an argument list and only under the generated-projects directory.
