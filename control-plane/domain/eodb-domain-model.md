# EODB domain model for the factory

This is the small model the generator is allowed to build. It is derived from the six applications, not from a generic government template. The comparison is in `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`.

## Types the pilot can persist

- Investor application: name, email, mobile, optional unit name, status, state code.
- Status values for the pilot: Draft, Submitted, UnderReview. A requirement that says the application can be rejected adds Rejected. Nothing else is added.

## Types the blueprint may name, and the pilot does not generate

- Service catalogue row (department, service). Nivesh Mitra mostly uses a controller per department. That is a growth pattern, not the target.
- Department selection on a case. TG-iPASS calls `insertDepartmentProcess`. Nivesh Mitra saves `DeptWiseWizard` as jsonb. Meghalaya calls `USP_INSCFEDEPARTMENTAPPROVALS`. These are three stores, not one algorithm.
- Document slot. Storage keys from TTAP S3 paths are not portable.
- Fee demand. No shared calculator exists. `USP_GETCFEAPPROVALSWITHFEE` is a name, not a formula.
- Payment attempt. Gateways observed: Razorpay (Meghalaya), Cashfree/Union (Nivesh Mitra), APOnline (TTAP).
- Query between officer and applicant.
- Integration outbox for NSWS, SMS, and locker. Each state has its own client.

## Identifiers

Existing systems use loosely typed string or integer ids (`userid`, `unitid`, entrepreneur id). The pilot uses `Guid` for the new application's own rows. Do not reuse production id schemes.

## State configuration

`StateProfile` in the generated `appsettings.json` holds the state code and display name. Department lists and fee schedules stay out of C# until an approved requirement states them.
