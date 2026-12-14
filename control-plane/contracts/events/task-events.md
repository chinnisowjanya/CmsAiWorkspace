# Task events

The factory does not publish to a bus. The audit table is the event log.

Recorded actions include `start`, `approve`, `index`, and each MCP tool name. AI usage is a separate table: provider, model, token counts, cost (zero until a rate is set), and whether a fallback was used.

There is no Kafka topic and no Redis channel. Nivesh Mitra's Redis OTP cache stays inside that application.
