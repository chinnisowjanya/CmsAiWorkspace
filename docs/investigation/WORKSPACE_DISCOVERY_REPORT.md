# Workspace discovery report

Date: 11 December 2026  
Factory root: `D:\EODBDomainSpecific-AISoftware Factory`  
Method: directory inventory, Git metadata, project-file inspection, and reading of controllers, repositories, login code, and configuration structure. Secret values were not copied.

The factory directory was empty when this investigation started. It is not a Git repository. Source applications were left in their existing folders. They are referenced by `source-applications/manifest.json` and are not copied into this tree.

No manager-supplied "Agent-Ready Workspace Architecture Proposal" file was found in the factory folder or the loaded repositories. The control plane in this repository follows the brief in the build request, constrained by what the source applications actually do.

## 1. Workspace inventory

Cursor loaded these roots:

| Root | Role | Git | Branch | Commit | Commits | Remote |
|---|---|---|---|---|---|---|
| `D:\EODBDomainSpecific-AISoftware Factory` | New factory. Was empty. | No | — | — | — | — |
| `D:\TGIPASSV1` | Telangana TG-iPASS, legacy Web Forms plus .NET 10 module APIs | Yes | `Development/modern-dev` | `37d55f5` | 112 | `https://github.com/chinnisowjanya/TSIPASS_V1` |
| `D:\TGIPASS\UPSWS3.0` | Uttar Pradesh Nivesh Mitra 3.0 web application | Yes | `Development` | `23e82e050` | 10,799 | `https://github.com/Sangem1985/UPSWSEAPPLICATION.git` |
| `D:\UPSWSAPI` | Uttar Pradesh Nivesh Mitra APIs | Yes | `Sai_Krishna` | `09b41dd4` | 4,229 | `https://github.com/Sangem1985/UPSWSAPI` |
| `D:\MIPA` | Meghalaya Invest / UIP (MIPA) | Yes | `master` | `89e29a54` | 2,757 | `https://github.com/Sangem1985/MeghalayaUIP` |
| `D:\TTAPV1` | Telangana incentive portal (TTAP) | Yes | `main` | `45d456f` | 176 | `https://github.com/Sangem1985/TTAP` |
| `D:\TGIndustries` | Telangana Industries department portal | Yes | `Development` | `39d0865` | 3 | `https://github.com/Sangem1985/TGIndustries.git` |

`D:\TGIPASS\UPSWS3.0` is Uttar Pradesh Nivesh Mitra. It is not Telangana TG-iPASS. The folder name `TGIPASS` on disk is a container. TG-iPASS source that is loaded in this workspace is `D:\TGIPASSV1`.

Other EODB-related folders exist on `D:\` and were not loaded as workspace roots, so they were not treated as source of truth: `D:\TG-iPASS-MVC-Core`, `D:\TS-iPASSFinal`, `D:\TSIPASS_V2_Modernised`, `D:\TTAP`, `D:\TTAP2.0`, `D:\UPSWSCursorAi`, `D:\UPSWSUmbraco`, `D:\NiveshMitraDeptForm`. `D:\UPSWSCursorAi` has the same top-level solution shape as `UPSWS3.0` and was not inspected as a separate product.

None of the six source repositories contain `AGENTS.md` or a `.cursor` rules directory.

## 2. State-wise application inventory

### Telangana — TG-iPASS (`D:\TGIPASSV1`)

Solution set from `README.md` and the repository layout:

- `TGiPASS.Platform.sln` — Ocelot gateway, 12 module APIs, building blocks, tests.
- `TGiPASS.Web.sln` — ASP.NET Web Forms site.
- Per-module solutions under `src\Modules\<Module>\`.
- `TGiPASS.Modules.Other.slnx` — App_Code classes that were not in `General.cs`.

The site remains ASP.NET Web Forms on .NET Framework 4.8.1 (`src\Web\TSIPASS_V1`). Database access is being moved behind an Ocelot gateway to .NET 10 APIs. `README.md` (status date 11 Nov 2026) states:

- `General.cs` exposes 1,206 methods through a facade, covering 96% of site calls.
- Page code-behind files contain 1,482 stored-procedure calls in 553 `.aspx.cs` pages.
- Commands inside a `SqlTransaction`, inline SQL, `ExecuteReader` / `SqlHelper`, and some App_Code data classes still talk to SQL Server directly.

`src\Web\TSIPASS_V1\App_Code\Common\General.cs` is about 100,164 lines (about 82,038 non-blank). It is a transaction-script data access class, not a domain model. Module domain projects such as `TGiPASS.Modules.Registration.Domain` currently contain `ModuleInfo.cs` with `DomainModelApproach = "Transaction script"`. The module APIs are RPC-style wrappers. Example: `CfeApprovalsController` documents each action as `General.<method>` and the stored procedure it calls, and requires JWT (`[Authorize]`).

Gateway routes in `src\Gateway\TGiPASS.Gateway\ocelot.json`:

| Upstream | Port |
|---|---|
| `/api/identity` | 5101 |
| `/api/grievance` | 5111 |
| `/api/registration` | (registration module) |
| `/api/cfe-approvals` | CFE module |
| `/api/cfo-approvals` | CFO module |
| `/api/reports` | reports |
| `/api/renewals` | renewals |
| `/api/inspections` | inspections |
| `/api/incentives` | incentives |
| `/api/payments` | payments |
| `/api/masters` | masters |
| `/api/other` | 5112 |

Modules on disk: Identity, Grievance, Registration, CfeApprovals, CfoApprovals, Reports, Renewals, Inspections, Incentives, Payments, Masters, Other.

Building blocks: ApiClient (`netstandard2.0`), Contracts (`netstandard2.0`), Audit, Data, Files, Integration, Notifications, Security, ServiceHost, SharedKernel.

NSWS is implemented in App_Code (`Cls_nswswebapiafterpayment.cs`, `cls_nswsfilepullparmeters.cs`), switched by `NSWSIsserver` / PPE / test app settings. Those settings include access secrets. Values were not copied.

Login hashing in `IpassLogin.aspx.cs` uses `FormsAuthentication.HashPasswordForStoringInConfigFile(..., "MD5")`. API authentication is JWT HMAC-SHA256 issued by the Web Forms facade, five-minute lifetime, issuer `TGiPASS.Web`, audience `TGiPASS.Api` (`TGiPASS.Security.SecurityExtensions`).

Connection string name observed in `General.cs`: `TSiPASSSkils` (SQL Server via `System.Data.SqlClient`). The value was not read into this report.

Rough file census, excluding `.git`, `bin`, `obj`, `packages`: 5,847 files, including 2,116 `.aspx`, 2,028 `.cs`, 155 `.js`, 54 `.wsdl`.

### Uttar Pradesh — Nivesh Mitra web (`D:\TGIPASS\UPSWS3.0`)

`UPSWSEAPPLICATION.sln`. Four SDK projects, all `net8.0`:

- `UPSWS.Domain`
- `UPSWS.Application`
- `UPSWS.Infrastructure`
- `UPSWSEAPPLICATION` (`Microsoft.NET.Sdk.Web`) — ASP.NET Core MVC

MVC areas: Admin, Common, Department, Entrepreneur, HelpDesk, SuperAdmin.

Entrepreneur controllers are largely one department or scheme per controller (Labour, CFE, CFO, incentives, land allotment, UPPCL, tourism, excise, legal metrology, and others). This is a department-form front end, not a single generic form engine.

Census: 2,780 files, including 1,148 `.cs`, 595 `.cshtml`, 567 `.js`. No `.aspx`. Eight `.docx`, 27 `.xlsx`, five `.pdf` are present; they were not treated as a complete SRS set.

`UPSWS.Infrastructure\InfrastructureServiceRegistration.cs` contains a commented `UseNpgsql` registration. The live data API is the separate `UPSWSAPI` repository.

### Uttar Pradesh — Nivesh Mitra APIs (`D:\UPSWSAPI`)

`UPSWSAPI.sln`, 60 `net8.0` projects. Style is API / Application / Domain / Infrastructure per service, plus `Microservices\Shared`.

Services present as projects:

- ApiGateway, WebApiGateway
- AuthService, ClientService, DigiLockerService
- DocumentService (API project only in the solution)
- GrvFeedbackService, HelpDeskService
- NSWSService, PaymentService, PaymentWorkerService
- PublicDomain, ReportsService, SMSService
- UPSWSWebAPI (the large department and CAF API)
- UserActivityWorker, WebHookWorkerService

`Shared.Infrastructure.Implementation.DbConnectionFactory` constructs `NpgsqlConnection`. `DapperUtility` calls PostgreSQL functions and JSON/jsonb helpers. `CAFRepository.GetCFECAFDetails` calls `fun_get_cafdetails`. `CAFCommon` names `fn_get_renewal_next_prev_urls` and `fn_get_additional_next_prev_urls`. `SaveDeptWiseWizardAsync` persists a `List<DeptWiseWizard>` through `CallJsonBFunctionAsync`.

AuthService issues JWTs, hashes passwords, verifies email with an AES payload, and stores OTPs through `IRedisCacheService` (`UserService`). Redis is a real dependency of this application, not of the factory.

PaymentService `S2SController` handles Union / Cashfree webhooks (`UnionCashfreeClient`) for `PAYMENT_SUCCESS_WEBHOOK`, `PAYMENT_FAILED_WEBHOOK`, and `PAYMENT_USER_DROPPED_WEBHOOK`.

`NSWSController.PostNSWSUserRegistration` inserts a user and then pulls CAF. Comments in that controller say outbound NSWS calls are logged in `NSWSService`.

The folder `D:\UPSWSAPI\UPSWSAPI` contains `bin` and `obj` for `net9.0` and Npgsql assemblies, and no `.cs` source. It is not one of the 60 projects in the solution. Treat it as a stale build output, not as an active host.

Census: 1,486 files, 1,251 `.cs`, no `.sql` scripts in the tree. Database behaviour lives in PostgreSQL, which is not in this workspace.

### Meghalaya — Invest Meghalaya (`D:\MIPA`)

`MeghalayaUIP.sln`. Classic layered .NET Framework applications:

| Project | Target |
|---|---|
| MeghalayaUIP (Web Forms UI) | v4.8 |
| MeghalayaAPI | v4.8, ASP.NET Web API 2 (`System.Web.Http.ApiController`, `RoutePrefix`) |
| MeghalayaUIP.BAL, DAL, IDAL, Common, Payments | v4.7.2 |

BAL folders: CFE, CFO, PreReg, Renewal, INCENTIVE, HS, FILMS, SVRC, PS, LAB, Amendment, Certificate, Report, Common (login, masters, PCB integration).

UI areas under `MeghalayaUIP\User`: Amendment, CFE, CFO, Dashboard, DistrictServices, Films, Grievance, HelpDesk, HS, INCENTIVE, LA, ParkingScheme, Payments, PreReg, Renewal, Services.

Data access is ADO.NET to SQL Server. `CFEDAL` opens `ConnectionStrings["MIPASS"]` and runs procedures named in `MeghalayaUIP.Common.CFEConstants`, for example:

- `USP_GETCFEENTREPRENEURDATA`
- `USP_INSCFEENTREPRENEURDETAILS`
- `USP_GETCFEAPPROVALSWITHFEE`
- `USP_INSCFEDEPARTMENTAPPROVALS`
- `USP_DELETECFEDEPARTMENTAPPROVALS`
- `USP_GETPREREGANDCFEUSERDASHBOARD`

`CFEConstants` is 1,178 non-blank lines of procedure names. Procedure bodies are not in the repository except a small Meghalaya road-cutting set under `MeghalayaUIP\Scripts\` (`USP_ROADCUTTING_*`, dashboard variants). Those scripts are the only substantial checked-in SQL found in the six repos.

Payments: Razorpay (`RazorpayApiPayment.aspx`, `PaymentApiHelper.CreateRazorpayOrder`). API also has `AxisCorporateController`. Identity: `TokenController` (`api/token/generatetoken`) checks `ClientId`, `ClientSecret`, and `JwtSecretKey` from `appSettings` and issues a JWT. Entity Locker controllers: `EntityLockerController`, `EntityLockerOAuthController`. NSWS: `NSWSController` with `[Authorize]` and `RoutePrefix("api/NSWS")`. PCB: `PCBController`.

Census: 4,270 files, including 1,224 `.cs`, 514 `.aspx`, 568 `.pdf`, 13 `.sql`. One filename contains "FRS": `MeghalayaUIP\Documents\FILMS\Uploaded and Downloaded forms (FRS).pdf`. It was not parsed during discovery. The PDF corpus was not assumed to be an SRS library.

### Telangana — TTAP (`D:\TTAPV1`)

`TTAP.sln`. Two .NET Framework 4.8 projects: `TTAP` (Web Forms) and `TTAPAPI`.

Observed behaviour:

- Incentive applications, SLC / SVC agendas, COI application details, helpdesk, inspections (`UI\Pages\...`).
- SOAP client `TTAP.TSIPASSSERVICE.DepartmentApprovalSystem` (`Classfiles\DepartmentApprovalSystem.Local.cs` plus `Web References\TSIPASSSERVICE\departmentapprovalsystem.wsdl`). TTAP calls TG-iPASS rather than re-implementing the single window.
- Web references also exist for `APTONLINEPGSERVICE`, `APTONLINEFAILEDPGSERVICE`, and `APTONLINESMSGATEWAY`.
- `ClsFileUpload` writes incentive attachments to Amazon S3 and can accept a DigiLocker byte array (`IncentiveFileUploadingfromDigilocker`).
- The working tree contains uploaded incentive PDFs under `IncentivesAttachmentsNew\` and text error logs under `UI\Pages\ErrorLog\`. Those are operational data inside a source tree. The factory indexer must skip them.

Census: 1,533 files, including 617 `.cs`, 273 `.aspx`, 23 `.cshtml`, 21 `.pdf`, 4 `.wsdl`.

### Telangana — Industries portal (`D:\TGIndustries`)

`industriesCode.sln` is a Visual Studio **Web Site** project (project type GUID `E24C65DC-7377-472B-9ABA-BC803B73C61A`), target `.NETFramework,Version=v4.8.1`. There is no `.csproj`. Code-behind compiles from `App_Code` and page files.

`Login.aspx.cs` redirects to `newLogin.aspx`. The same page still contains a query-string path that places a user id and password onto the login form and posts it. Passwords are encrypted with Rijndael and a static key. A commented SQL connection example is present in that file. None of those values are repeated here.

`Department\` is an officer workflow UI: dashboards for GM, IPO, JD, commissioner and assistants; coal and alcohol inspection; raw-material allotment; DIPC agenda and proceedings; query responses. This is a department back-office, not an investor single window.

Census: 2,109 files, including 466 `.aspx`, 339 `.cs`, 92 `.js`. Some `.svn-base` files remain. Connection string name used by login: `RMConnection`.

## 3. Technology stack matrix

| Concern | TG-iPASS | Nivesh Mitra web | Nivesh Mitra API | Meghalaya | TTAP | TG Industries |
|---|---|---|---|---|---|---|
| Runtime | .NET Framework 4.8.1 site + .NET 10 APIs | .NET 8 | .NET 8 | .NET Framework 4.7.2 / 4.8 | .NET Framework 4.8 | .NET Framework 4.8.1 website |
| UI | ASP.NET Web Forms, jQuery | ASP.NET Core MVC Razor | None (HTTP APIs) | ASP.NET Web Forms | ASP.NET Web Forms | ASP.NET Web Forms |
| API style | RPC POST per legacy method, Ocelot | MVC controllers call APIs | REST-style controllers, Dapper | ASP.NET Web API 2 | Web Forms + `TTAPAPI` | Page postbacks |
| Database | SQL Server stored procedures | Does not own the database | PostgreSQL functions, JSON/jsonb | SQL Server stored procedures | SQL Server (via its own data classes and TS-iPASS) | SQL Server |
| ORM / access | ADO.NET `SqlClient`, facade | HTTP / commented Npgsql | Dapper + Npgsql | ADO.NET + `SqlHelper` | ADO.NET | ADO.NET in pages |
| Auth | Forms + MD5 on the site, JWT to APIs | Account/session controllers | JWT, email OTP, Redis | JWT client credentials, forms login | Web Forms login | Forms login, query-string auto-login |
| Payments | Payments module API | Payment controllers and views | Cashfree / Union webhook | Razorpay, Axis corporate path | APOnline payment SOAP | Not a payment gateway |
| Documents | Files building block, page uploads | Attachment flows | DocumentService API, DigiLocker service | Page uploads | S3 + DigiLocker bytes | Page uploads |
| National window | NSWS pull / redirect in App_Code | NMSWP / SSO controllers | NSWSService | `api/NSWS` | Through TS-iPASS | Not observed |
| CI | GitHub Actions `ci-cd.yml`, `build.ps1`, IIS scripts | Not the primary pipeline | Solution present | `azure-pipelines.yml` | `azure-pipelines.yml` | Not observed |
| Tests | Architecture, contract, golden master, journeys, parity (`net481`), smoke, SOAP, unit | Not inventoried as a suite | Not a first-class test tree | Not a first-class test tree | Not a first-class test tree | None |

Local machine used for this factory (verified by command):

- .NET SDK `10.0.401` (also `9.0.308`)
- Node `v22.14.0`
- Git `2.50.0.windows.2`
- Docker: not installed
- psql: not installed

## 4. Architecture comparison

Three generations are in the workspace at the same time.

1. **Page-and-procedure.** TG Industries, TTAP, Meghalaya UI, and TG-iPASS Web Forms put business rules in code-behind and stored procedures. Meghalaya at least splits BAL/DAL and keeps procedure names in constant classes. TG-iPASS concentrates thousands of procedures behind `General`.
2. **Strangler facade.** TG-iPASS .NET 10 modules preserve procedure behaviour behind RPC endpoints so the Web Forms site can switch per module (`UseApi:<Module>`, `UseApi:PageSql`). The domain layer is a label, not an entity model.
3. **Service front end over database functions.** Nivesh Mitra 3.0 puts HTTP and Dapper in .NET 8 and leaves CAF, wizard, and department behaviour in PostgreSQL functions. The web app is organised by department controller, so a new department usually means a new controller and views.

Shared shape across products:

- Investor, unit, and application identifiers are strings or loosely typed ids, not a shared canonical model.
- Department approval is data-driven (wizard rows, procedure parameters, or TS-iPASS SOAP), not a shared workflow engine such as Elsa or Windows Workflow.
- Fee amounts are computed in procedures or department-specific code. A reusable fee formula was not found.
- Integration adapters are state-specific (NSWS, Razorpay, Cashfree, APOnline, Entity Locker, DigiLocker, PCB, UPPCL).

## 5. Database inventory

| Store | Where it is visible | What is in Git |
|---|---|---|
| SQL Server `TSiPASSSkils` | TG-iPASS `General` and pages | Almost no `CREATE PROCEDURE` scripts. Behaviour is implied by procedure names in C# and by comments on .NET 10 actions. |
| PostgreSQL | UPSWS API `DbConnectionFactory`, `DapperUtility`, `CAFRepository` | Function names only (`fun_get_cafdetails`, `fn_get_renewal_next_prev_urls`, jsonb save functions). No schema dump. |
| SQL Server `MIPASS` | Meghalaya DAL | Procedure names in `*Constants` classes. Body scripts for road cutting only. |
| SQL Server `RMConnection` | TG Industries login | No script inventory. |
| TTAP database | TTAP data classes | Not scripted in the paths reviewed. |

The factory cannot replay production databases from this workspace. Indexing must store procedure **names and call sites**, and must say when the body is absent.

## 6. API inventory (representative, not every action)

TG-iPASS module routes are listed in section 2. Actions are POST RPC methods. `CfeApprovalsController` alone maps many `General` methods (`RetriveLink` → `sp_RetriveLinkByCFEid`, `insertDepartmentProcess`, forest and certificate queries).

Nivesh Mitra `UPSWS.API` controllers include `CAFController`, `CFEController`, `CFOController`, `ServiceController`, `ScrutinyController`, `AttachmentController`, `UserManagementController`, and department controllers (Labour, UPPCL, Tourism, Excise, Land Allotment, and others). `CAFController` routes include:

- `GET api/CAF/GetCFECAFDetails/{userid}/{unitid}`
- `GET api/CAF/get-department-services`
- `POST api/CAF/save-dept-wise-wizard`
- `GET api/CAF/get-department-services-wizard`

Auth routes include `POST api/Auth/Register` and `POST api/Auth/verifyEmail`. Payment routes include `api/S2S` webhooks and `api/Payment/updateTransactionDetailBeforePayment`.

Meghalaya Web API controllers: `LoginController`, `TokenController`, `CFEProcessController`, `CFOProcessController`, `NSWSController`, `PaymentController`, `EntityLockerController`, `EntityLockerOAuthController`, `PCBController`, `SARALController`, `AxisCorporateController`, `MIPAController`, `MeghalayaController`.

TTAP integrates through SOAP `DepartmentApprovalSystem` rather than the .NET 10 TG-iPASS gateway.

## 7. Authentication and authorisation

| Application | Mechanism observed |
|---|---|
| TG-iPASS site | Forms login, MD5 hash of password plus session value |
| TG-iPASS APIs | Bearer JWT, HMAC-SHA256, short lifetime |
| Nivesh Mitra | JWT, password hash, email verification, OTP in Redis |
| Meghalaya API | Client-id / client-secret JWT (`api/token/generatetoken`) plus `[Authorize]` on NSWS |
| TG Industries | Forms login. Query-string credential path and static symmetric key in `Login.aspx.cs` |
| TTAP | Web Forms login plus trusted calls into TS-iPASS |

No shared identity provider exists. A generated state application must get its own identity configuration. It must not reuse these keys or hash algorithms.

## 8. Build, test, and deployment

- TG-iPASS: `build.ps1`, `run-local.ps1`, `run-services.ps1`, `deploy-iis.ps1`, `DEVELOPER_GUIDE.md`, `DEPLOYMENT_GUIDE.md`, `CICD_GUIDE.md`, GitHub Actions. Local ports are part of the operational contract (APIs 5101–5112, gateway 5000, site 8080).
- Meghalaya and TTAP: Azure Pipelines YAML at the repository root.
- Nivesh Mitra: solution and project files; a single root README was not the operational source.
- TG Industries: Visual Studio website precompile. Three commits on `Development`.

The factory does not build these solutions as part of its own CI. They stay read-only inputs.

## 9. Documentation and requirements files

A governed SRS/FRS/BRS set for a new state was not in the factory folder. Source trees contain operational documents (PDFs, Word, Excel) mixed with images and, in TTAP, citizen uploads. Discovery did not OCR those files. The document engine can ingest them later, one approved file at a time.

TG-iPASS markdown that is operational rather than a business SRS: `README.md`, `DEVELOPER_GUIDE.md`, `DEPLOYMENT_GUIDE.md`, `CICD_GUIDE.md`, `MIGRATION_REPORT.md`.

## 10. Reusable code candidates

Safe to **study** and cite. Not safe to reference as runtime assemblies from a generated state app.

| Candidate | Why it is useful | Why it is not a shared library |
|---|---|---|
| TG-iPASS module list and Ocelot route map | Stable bounded contexts already named | Implementations are procedure wrappers |
| TG-iPASS building blocks (Security, Files, Notifications, Audit) | Shows which cross-cutting seams a new platform needs | Written for the strangler, JWT claims, and SQL Server facade |
| Nivesh Mitra `CAFRepository` + `DeptWiseWizard` | Concrete department-wise CAF selection API | PostgreSQL function names are environment-specific |
| Nivesh Mitra service split (Auth, Payment, NSWS, Document, SMS, Reports) | Deployment seams for integrations | Redis, Cashfree, and NSWS credentials are baked into hosting |
| Meghalaya `CFEConstants` + `CFEBAL` / `CFEDAL` | Explicit map from CFE steps to procedures | SQL Server procedure contract; BAL often returns `DataSet` |
| Meghalaya road-cutting SQL | Rare checked-in workflow SQL | State-specific PWD/SDO flow |
| TTAP S3 upload and TS-iPASS SOAP client | Document and cross-system approval patterns | Tied to APOnline, AWS, and TS-iPASS WSDL |

## 11. Technical incompatibilities

- .NET Framework 4.7.2/4.8/4.8.1 and .NET 8 and .NET 10 cannot be one process.
- SQL Server stored procedures and PostgreSQL functions do not share a dialect, naming scheme, or transaction style.
- Web Forms page events and ASP.NET Core MVC do not share a UI runtime.
- TG-iPASS RPC POST endpoints are not the same contract as Nivesh Mitra resource-style routes.
- Identity primitives differ (MD5 forms auth, JWT client credentials, JWT user tokens, Redis OTP).
- `General.cs` cannot be semantically compiled with Roslyn without the legacy website's references, `App_Code` dependencies, and `System.Web`. Syntax and line spans are available. Full semantic binding is not.

## 12. Security concerns

These are reasons for factory controls, not a vulnerability write-up.

- Configuration files in the source trees contain live connection strings, JWT secrets, NSWS access values, SMTP credentials, and payment keys. The factory must not copy those values into Git, logs, embeddings, or external model prompts.
- TG Industries `Login.aspx.cs` can log a user in from query-string credentials and uses a hard-coded cipher key.
- TG-iPASS still hashes passwords with MD5.
- TTAP stores uploaded incentive PDFs and error logs in the Git working tree.
- Meghalaya token configuration is read from `appSettings` (`ClientId`, `ClientSecret`, `JwtSecretKey`).
- Several codebases use `throw ex`, string-concatenated SQL risks may exist in pages that were not line-reviewed, and Web Forms apps rely on session state.
- A commented SQL authentication example is present in TG Industries login code.

Factory rules that follow from this:

- Source roots are read-only.
- Indexers redact lines that look like secrets before storage.
- External model calls do not receive source text unless `AI:AllowExternalSourceTransmission` is explicitly true.
- Generated apps do not receive production connection strings.
- Nothing in the factory deploys to a government environment.

## 13. Existing infrastructure the factory can reuse

- Patterns and names from the applications above, as documented provenance.
- The local .NET 10 SDK, which TG-iPASS already standardises on (`global.json` asks for `10.0.100` with `latestFeature` roll-forward).
- Git, already used by every source repository.

Not available on this machine, so not required to boot the factory: Docker, PostgreSQL, Redis, Kafka, Kubernetes. Nivesh Mitra's Redis dependency stays inside Nivesh Mitra.

## 14. Recommended target architecture

See `docs/architecture/SYSTEM_ARCHITECTURE.md`.

Summary of the decision:

- Build the factory as a .NET 10 modular monolith in this folder.
- Persist factory metadata in SQLite so the platform runs without Docker.
- Ship a PostgreSQL script, including optional pgvector, for a later host.
- Keep one agent runtime and fifteen JSON definitions.
- Retrieve code by symbol and keyword first, and use a local deterministic embedding only as a second signal.
- Generate a new state solution that does not project-reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.
- Stop generation behind a human approval record.

## 15. Investigation limits

- `General.cs` was not read end to end. Module behaviour was taken from the TG-iPASS README, gateway routes, `ModuleInfo`, and `CfeApprovalsController`.
- PostgreSQL function bodies and most SQL Server procedure bodies are not in Git.
- PDF and Word corpora were inventoried by extension and one FRS filename, not extracted.
- Department controllers in Nivesh Mitra were listed, not compared line by line.
- No production database was connected.
