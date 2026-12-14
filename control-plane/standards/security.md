# Security standard

The policy text is `control-plane/governance/security-policy.md`.

Rules that the code enforces:

- Indexer redacts lines that look like passwords, secrets, API keys, connection strings, or JWT secrets before they are stored.
- Generated trees are scanned for `Password=`, `AccountKey`, `JwtSecret`, and `User ID=`.
- External models do not receive source text unless `AI:AllowExternalSourceTransmission` is true.
- Path arguments must stay inside the configured root.
- Build and test tools do not take a shell string.

Known weaknesses in the reference systems (MD5 passwords, query-string login, a static cipher key, connection strings) are named in the discovery report. The values are not repeated here and must not be copied.
