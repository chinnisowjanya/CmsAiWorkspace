# Processes that appear in more than one state

Source of the comparison: `docs/investigation/EODB_COMMON_DOMAIN_ANALYSIS.md`. Catalogue keys are in `knowledge-base/eodb-module-catalog.json`.

| Process | Where it was seen | What is safe to reuse |
|---|---|---|
| Investor registration | TG-iPASS Registration, Nivesh Mitra `AuthController.Register`, Meghalaya `PreRegBAL` | The idea of a party with name, email, and mobile. Not the password hash, OTP store, or procedure. |
| Common application form | Nivesh Mitra CAF, Meghalaya questionnaire, TG-iPASS CFE questionnaire wrappers | A case that collects answers. Not `fun_get_cafdetails` or `USP_INSCFEQUESTIONNAREDETAILS`. |
| Consent to establish / operate | TG-iPASS, Nivesh Mitra, Meghalaya | Separate CFE and CFO tracks. |
| Department-wise routing | `insertDepartmentProcess`, `SaveDeptWiseWizardAsync`, `InsertCFEDepartmentApprovals`, TTAP SOAP client | The fact that a case is sent to selected departments. Three stores, not one algorithm. TTAP calls TG-iPASS; it does not own the router. |
| Payment | Razorpay in Meghalaya, Cashfree/Union webhooks in Nivesh Mitra, APOnline SOAP in TTAP, `/api/payments` in TG-iPASS | A payment attempt record. Not a fee formula or gateway keys. |
| Documents | Nivesh Mitra attachments, TTAP S3 upload, Meghalaya enclosure page | A document slot. Not bucket paths or citizen files. |
| Incentives | All four investor systems, with different screens | A later module. The pilot does not generate it. |
| Grievance and inspection | TG-iPASS modules, Nivesh Mitra services, Meghalaya pages, TG Industries coal inspection | Separate from investor intake. |
| NSWS | Three clients | An integration outbox, configured per state. |
| MIS | Reports modules and department report pages | A report name is not a shared schema. `dashboard` and `report` are broad keywords. |

The generator currently writes only the investor application slice. The other rows may appear in a blueprint and stay unimplemented.
