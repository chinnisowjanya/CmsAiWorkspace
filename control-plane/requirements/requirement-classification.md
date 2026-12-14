# Requirement classification

Implemented in `RequirementPipeline.Classify`. The order is fixed:

1. `non-functional` when the sentence says non-functional, response time, availability, starts with `NFR`, or contains both "respond" and "second".
2. `integration` when it says payment gateway, integrat, nsws, digilocker, or sms.
3. `new-functionality` when no catalogue keyword scores at least 0.2.
4. `state-specific` when the best module's commonality is `state-specific`.
5. `department-specific` only when the sentence says "department" and the module key is `department-service-catalogue` or `scrutiny-query`. Those two keys are not in the current catalogue, so this branch does not fire today.
6. Otherwise `common-eodb`.

A vague sentence (`etc`, `TBD`, `reasonable`, `as applicable`, or "should" without "shall" or "must") is marked ambiguous and receives a gap reason. Ambiguity does not change the class by itself.

Equal catalogue scores keep the earlier module in `eodb-module-catalog.json`. `common application form` is listed before `consent to establish`, so a sentence that hits both is classified against `caf`.

The extractor keeps numbered `FR`, `BR`, `NFR`, and `REQ` lines, and other lines that say shall, must, should, or will. It does not invent a requirement when a file yields none.
