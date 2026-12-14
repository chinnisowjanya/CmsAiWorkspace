# EODB common domain analysis

Date: 11 December 2026  
Evidence base: the six loaded repositories named in `WORKSPACE_DISCOVERY_REPORT.md`.  
Rule used while writing this file: the same English name does not mean the same business behaviour. "Common" means the capability exists, with different persistence and different department rules, in more than one state system. It does not mean the code can be shared as a binary.

Commonality values:

- **common** — present in at least two states, with the same investor-facing intent.
- **partial** — present, but one state implements only a slice, or the flows diverge enough that a generator must treat the rules as configuration.
- **state-specific** — observed in one product and not established elsewhere.

Reusability values:

- **pattern** — copy the idea into a new model, with provenance. Do not reference the project.
- **cite** — point agents at a path. Do not generate from the body until a human has read it.
- **do-not-lift** — secrets, hashes, page script, or citizen uploads.

## Module catalogue

### 1. Investor registration

| | |
|---|---|
| Commonality | common |
| Applications | TG-iPASS, Nivesh Mitra, Meghalaya. TTAP assumes an investor already known to TS-iPASS. TG Industries has officer users, not investor self-registration. |
| Paths | TG-iPASS `src\Modules\Registration`, `IpassLogin.aspx.cs`. Nivesh Mitra `AuthService` (`AuthController.Register`, `UserService.RegisterUserAsync`), `UPSWSEAPPLICATION\Controllers\RegistrationController.cs`. Meghalaya `PreRegBAL`, `CommonBAL\LoginBAL.cs`, `User\PreReg`. |
| Important symbols | `TGiPASS.Modules.Registration.Domain.ModuleInfo` (name only). `AuthController.Register`. `UserService` password hash and JWT. `CFEBAL.InsertEntrepreneurDet` → `CFEDAL` → `USP_INSCFEENTREPRENEURDETAILS`. |
| API / data | TG-iPASS `/api/registration` RPC. Nivesh Mitra `POST api/Auth/Register` and PostgreSQL via Dapper. Meghalaya SQL Server procedures. |
| Reusability | pattern for the fields "investor must exist before a unit application". do-not-lift for MD5, AES email tokens, and Redis OTP. |
| Risks | Identifiers are strings. Email verification expiry is hard-coded in Nivesh Mitra (`24` hours, IST offset `AddHours(5).AddMinutes(30)`). That clock rule is Uttar Pradesh hosting, not a national rule. |

### 2. Common Application Form and pre-establishment questionnaire

| | |
|---|---|
| Commonality | common as an intent, partial as a form |
| Applications | TG-iPASS CFE questionnaire inside `General` and `cfe-approvals`. Nivesh Mitra `CAFController` / `CAFRepository`. Meghalaya `CFEBAL` questionnaire methods. |
| Paths | `UPSWS.API\Controllers\CAFController.cs`, `UPSWS.Infrastructure\Repositories\CAFRepository.cs`, `UPSWS.Infrastructure\Data\CAFCommon.cs`. `MeghalayaUIP.BAL\CFEBAL\CFEBAL.cs`, `MeghalayaUIP.DAL\CFEDAL\CFEDAL.cs`, `MeghalayaUIP.Common\CFECommon.cs` (`CFEConstants`). TG-iPASS `CfeApprovalsController`. |
| Important symbols | `GetCFECAFDetails` → `fun_get_cafdetails`. `SaveDeptWiseWizardAsync` → jsonb function. `InsertQuestionnaireCFE` → `USP_INSCFEQUESTIONNAREDETAILS`. `GetApprovalsReqWithFee` → `USP_GETCFEAPPROVALSWITHFEE`. |
| API dependencies | Nivesh Mitra CAF is a JSON string returned from PostgreSQL, not a C# aggregate. Meghalaya returns `DataSet`. TG-iPASS returns `TabularResult`. |
| Reusability | pattern: one application, many department sections. cite procedure and function names. Do not assume the JSON shape of `fun_get_cafdetails` without a database. |
| Risks | Nivesh Mitra's wizard is the closest thing to a generic CAF. TG-iPASS and Meghalaya encode sections (land, power, fire, forest, line of manufacture, raw material) as separate procedures. A generator that emits one state's section list for another state will be wrong. |

### 3. Consent / permission to establish (CFE) and to operate (CFO)

| | |
|---|---|
| Commonality | common names, partial behaviour |
| Applications | TG-iPASS modules `CfeApprovals` and `CfoApprovals`. Nivesh Mitra `CFEController`, `CFOController`. Meghalaya `CFEBAL`, `CFOBAL`, `CFEProcessController`, `CFOProcessController`. |
| Paths | `src\Modules\CfeApprovals`, `src\Modules\CfoApprovals`. `Microservices\UPSWSWebAPI\UPSWS.API\Controllers\CFEController.cs` and `CFOController.cs`. `MeghalayaUIP.BAL\CFOBAL`. |
| Symbols | `CfeApprovalsController` actions such as `RetriveLink` (`sp_RetriveLinkByCFEid`) and `insertDepartmentProcess`. Meghalaya `InsertCFEDepartmentApprovals`. |
| Reusability | pattern for the two-stage establish-then-operate lifecycle. cite for procedure lists. |
| Risks | CFO in one state includes factory licence and pollution consent; in another it is a different checklist. The factory must keep checklists in state configuration. |

### 4. Department and service catalogue

| | |
|---|---|
| Commonality | common |
| Applications | All investor-facing systems. TG Industries is itself one department. |
| Paths | Nivesh Mitra `CAFController.GetDepartmentServices`, areas under `UPSWSEAPPLICATION\Areas\Entrepreneur\Controllers`. Meghalaya `USP_GET_SECTOR_DEPT`, `User\Services`. TG-iPASS masters module `/api/masters`. TTAP consumes departments through TS-iPASS. |
| Symbols | `GetDepartmentServicesAsync`, `DeptWiseWizard`, entrepreneur controllers named by department (Labour, UPPCL, Excise, Tourism, Legal Metrology, Boiler, PCB, and others). |
| Reusability | pattern: department and service are master data. do-not-lift controller-per-department as the target design. That pattern is how Nivesh Mitra grew; a new state should add a service row and a form definition before it adds a new MVC area. |
| Risks | Service codes such as `SC01032` appear in Nivesh Mitra view names (`ApprovalRevisedExtension_SC01032.cshtml`). They are Uttar Pradesh codes. |

### 5. Application processing, scrutiny, and query

| | |
|---|---|
| Commonality | common |
| Applications | TG-iPASS (`General`, page SQL), Nivesh Mitra `ScrutinyController` and `QueryHandlerController`, Meghalaya `SRVCQueryResponse.aspx`, TG Industries `QueryResponses.aspx` and role dashboards, TTAP helpdesk and incentive query uploads. |
| Paths | `UPSWS.API\Controllers\ScrutinyController.cs`. `MeghalayaUIP\User\Services\SRVCQueryResponse.aspx.cs`. `TGIndustries\Department\QueryResponses.aspx.cs`. |
| Reusability | pattern: raise query, applicant responds, officer resubmits. cite role names (GM, IPO, JD, commissioner) as Telangana Industries hierarchy, not as a national hierarchy. |
| Risks | TG Industries role pages are a separate product. Merging them into TG-iPASS roles without a requirement would mix two Telangana systems. |

### 6. Approval workflow and department routing

| | |
|---|---|
| Commonality | common intent, partial mechanism |
| Applications | TG-iPASS, Nivesh Mitra, Meghalaya, TTAP (by calling TS-iPASS). |
| Paths and symbols | TG-iPASS `CfeApprovalsController` comment and action for `General.insertDepartmentProcess` (`insertDepartmentProcess`). Nivesh Mitra `CAFRepository.SaveDeptWiseWizardAsync` and `DeptWiseWizard`. Meghalaya `CFEBAL.InsertCFEDepartmentApprovals` → `USP_INSCFEDEPARTMENTAPPROVALS`, and `DeleteDepartmentApprovals` → `USP_DELETECFEDEPARTMENTAPPROVALS`. TTAP `DepartmentApprovalSystem` SOAP client, WSDL `Web References\TSIPASSSERVICE\departmentapprovalsystem.wsdl`. |
| API dependencies | TG-iPASS stores the route in SQL Server procedures. Nivesh Mitra stores the selected departments through a PostgreSQL jsonb function. Meghalaya inserts and deletes approval rows with investor and unit parameters. TTAP does not own the router. |
| Reusability | cite. The factory search answer for "department-wise approval routing" must return these four call sites and must not invent a shared algorithm. |
| Risks | Parallel department approval versus sequential sign-off was not proven from the C# wrappers. The procedure and function bodies are outside Git. Any generated workflow engine is a new design and needs approval. |

### 7. NOC and similar clearances

| | |
|---|---|
| Commonality | partial |
| What was actually found | Clearances show up as department sections inside CFE: fire, forest, pollution (PCB), power (UPPCL), boiler, legal metrology. Nivesh Mitra has `LocInfrastructureProjectsIiepp2022Repository`. That name is an Uttar Pradesh incentive/infrastructure scheme (IIEPP 2022), not evidence of a generic letter-of-credit module. |
| Reusability | pattern only at the level "a clearance is a department service with its own form". do-not-lift scheme repositories into another state. |
| Risks | Calling every NOC a single module hides statutory differences (forest, fire, pollution, electricity). |

### 8. Document management

| | |
|---|---|
| Commonality | common |
| Applications | TG-iPASS Files building block and page uploads. Nivesh Mitra `AttachmentController`, `DocumentService.API` (API project only), DigiLocker service. Meghalaya enclosure pages (`SRVCUploadEnclosures.aspx`). TTAP `ClsFileUpload` to S3, including DigiLocker bytes. TG Industries attachment verification pages. |
| Symbols | `ClsFileUpload.IncentiveFileUploading`, `IncentiveFileUploadingfromDigilocker`, `AttachmentRepository`, `DigiLockerController`. |
| Reusability | pattern: store a document id, owner application id, and a storage key. do-not-lift AWS paths (`E/TTAP/IncentivesAttachmentsNew/...`) or the uploaded PDFs in the TTAP tree. |
| Risks | DocumentService has no Domain/Infrastructure projects in the solution. The real bytes may be handled elsewhere. This was not fully traced. |

### 9. Fee management

| | |
|---|---|
| Commonality | partial |
| Evidence | Meghalaya `GetApprovalsReqWithFee` → `USP_GETCFEAPPROVALSWITHFEE`. Nivesh Mitra payment DTOs record amounts coming back from the database. TG-iPASS fee logic sits in `General` and the Payments module. No shared C# fee calculator was found. |
| Reusability | cite the procedure name. The generator must not invent slabs, concessions, or rounding. |
| Risks | A requirement that says "compute the fee" without a schedule is ambiguous and must stay a gap. |

### 10. Payment gateway

| | |
|---|---|
| Commonality | partial (every investor system takes money; the gateways differ) |
| Applications | Meghalaya Razorpay (`RazorpayApiPayment.aspx`, `PaymentApiHelper.CreateRazorpayOrder`). Nivesh Mitra Cashfree / Union (`S2SController`, `UnionCashfreeClient`). TTAP APOnline SOAP (`APTONLINEPGSERVICE`, `APTONLINEFAILEDPGSERVICE`). TG-iPASS Payments module plus failed-payment pages under `UI\TSiPASS`. |
| Reusability | pattern: create a transaction, redirect, accept a server callback, reconcile. do-not-lift merchant keys or webhook secrets. |
| Risks | Callback authenticity is gateway-specific. The factory must not mark a payment paid from a browser redirect alone. Nivesh Mitra's webhook handler is the reference shape, not the reference credentials. |

### 11. Inspection

| | |
|---|---|
| Commonality | partial |
| Applications | TG-iPASS `/api/inspections`. Nivesh Mitra `Areas\Common\Views\Reports\InspectionDashboard.cshtml`. TG Industries coal and alcohol inspection pages (`CoalInspectionReportUpload.aspx`, `InspectionReport_Alcohol.aspx`, `InspectionsScheduled.aspx`). TTAP `HeadOfficeInspectionReport.aspx.cs`. |
| Reusability | pattern for schedule / report / upload. cite TG Industries pages as department inspection, not as the investor SWS inspection module. |
| Risks | Coal and alcohol inspections belong to the Industries department portal. They are not evidence that every SWS has those commodities. |

### 12. Incentives and subsidies

| | |
|---|---|
| Commonality | partial |
| Applications | TG-iPASS Incentives module. Nivesh Mitra `IncentiveController`, `InvestUpIncentiveController`, `OimsIncentiveController`, `MSMEIncentiveRepository`, `FrontEndLandSubsidyRepository`, tourism subsidy views. Meghalaya `INCBAL`, `User\INCENTIVE`. TTAP is primarily an incentive system (`frmNewIncentive.aspx`, SLC/SVC agendas, COI). |
| Reusability | pattern: incentive is its own case type with attachments and a committee step. do-not-lift TTAP committee names (SLC, SVC, DIPC) into another state. TG Industries `DipcReleaseProcedings.aspx` is the Telangana DIPC, which is related but not the same code base as TTAP. |
| Risks | TTAP already delegates departmental approval to TS-iPASS. A generated "incentives module" that also copies TG-iPASS approval will duplicate Telangana's split. |

### 13. Grievances and helpdesk

| | |
|---|---|
| Commonality | common as a capability, partial in product boundaries |
| Applications | TG-iPASS `/api/grievance`. Nivesh Mitra `GrievanceController`, `GrvFeedbackService`, `HelpDeskService`, HelpDesk area. Meghalaya `User\Grievance`, `User\HelpDesk`. TTAP `UI\Pages\Helpdesk`. |
| Reusability | pattern. Nivesh Mitra splits grievance feedback and helpdesk into services; TG-iPASS uses one module. Do not collapse them without a requirement. |

### 14. Notifications

| | |
|---|---|
| Commonality | common |
| Evidence | TG-iPASS `TGiPASS.Notifications`. Nivesh Mitra `SMSService` and email from `UserService` through `CommunicationUitility`. TTAP `APTONLINESMSGATEWAY`. Meghalaya pages such as `mailchecking.aspx`. |
| Reusability | pattern: send after a state change, record the attempt. do-not-lift SMS gateway credentials. |

### 15. MIS and reporting

| | |
|---|---|
| Commonality | common |
| Evidence | TG-iPASS `/api/reports`. Nivesh Mitra `ReportsService` and `ReportsController` in both the web app and `UPSWS.API`. Meghalaya `ReportBAL` and `Rpt*` style pages in TG Industries (`RptSTATUSOFPRESCRUTINYDEPARTMENTWISENew.aspx`). |
| Reusability | cite. Reports are mostly stored-procedure or function shaped. A new MIS should be a query over the new application's own tables, not a wrapper of another state's procedure. |

### 16. Renewals and amendments

| | |
|---|---|
| Commonality | partial |
| Evidence | TG-iPASS Renewals module. Nivesh Mitra `RenewalServiceController`, `fn_get_renewal_next_prev_urls`. Meghalaya `RenewalBAL`, `User\Renewal`, `AmendmentBAL`. Legal metrology auto-renewal views exist in Nivesh Mitra (`AutoRenewalDealerLicence.cshtml`). |
| Reusability | pattern for "a granted service can be renewed". Auto-renewal is department-specific and was only confirmed in Nivesh Mitra legal metrology views. |

### 17. Land allotment and related land services

| | |
|---|---|
| Commonality | state-specific to partial |
| Evidence | Strong in Nivesh Mitra: `LandAllotmentController`, `LandLeaseDeedController`, `LandPossessionController`, mortgage permission, change of land use. Meghalaya has `User\LA` and CFE land procedures (`USP_INSCFELANDDETAILS`, `USP_GETRETRIVECFELANDDET`). TG-iPASS has location queries (`GetShowLOcationofUnit` → `GetLocationofUnitbyDistrict`) which is siting, not allotment. |
| Reusability | cite Nivesh Mitra as the rich implementation. Do not generate an industrial-area allotment module unless the new SRS asks for it. |

### 18. National Single Window (NSWS)

| | |
|---|---|
| Commonality | partial |
| Evidence | TG-iPASS `Cls_nswswebapiafterpayment`. Nivesh Mitra `NSWSController.PostNSWSUserRegistration` and `ClientService` `NMSWPController` / `BackToNMSWPController` / `NM2_3_SSOController`. Meghalaya `api/NSWS`. |
| Reusability | pattern: accept a national investor redirect, store the correlation id, push status back. do-not-lift access id and secret. The three clients were not diffed for payload compatibility. |

### 19. Identity of officers and menus

| | |
|---|---|
| Commonality | partial |
| Evidence | Nivesh Mitra SuperAdmin user, menu, and level screens (`UserPageCreation.cshtml`, `CreateMenu.cshtml`, `CreateUserLevel.cshtml`). TG Industries hard-coded role dashboards. TG-iPASS Identity module. |
| Reusability | pattern for data-driven menus from Nivesh Mitra. cite TG Industries dashboards as examples of hard-coded roles to avoid. |

### 20. State-only capabilities (do not generalise)

| Capability | Where | Why it stays local |
|---|---|---|
| Road cutting, SDO permission, additional payment after payment | Meghalaya `MeghalayaUIP\Scripts\USP_ROADCUTTING_*.sql` and `RoadCuttingpermission.aspx` | Checked-in procedure bodies exist only here. Flow includes a PWD/SDO hand-off. |
| Films | Meghalaya `FILMSBAL`, Nivesh Mitra `FilmBanduController` | Two states have a film service. The forms were not shown to be the same. Treat as partial and off by default. |
| Parking scheme | Meghalaya `User\ParkingScheme` | Not seen elsewhere. |
| Coal and alcohol raw material | TG Industries `Department\coal*.aspx`, `*Alcohol*` | Department portal, not the SWS core. |
| DIPC proceedings | TG Industries `DipcReleaseProcedings.aspx` | Telangana committee. |
| SLC / SVC / COI incentive agendas | TTAP `UI\Pages\SLC`, `UI\Pages\SVC` | Telangana incentive governance. |
| Entity Locker | Meghalaya `EntityLockerOAuthController` | State integration. DigiLocker in Nivesh Mitra and TTAP is a related but separate adapter. |
| SARAL | Meghalaya `SARALController` | Not traced in the other states. |
| UPPCL electricity | Nivesh Mitra `UppclController` | Uttar Pradesh utility. |
| IIEPP 2022 LOC infrastructure | `LocInfrastructureProjectsIiepp2022Repository` | Scheme-specific. |

## Cross-cutting conclusion

A reusable EODB core that this workspace supports is small:

1. Party (investor or officer) and unit.
2. Service catalogue (department, service, clearance), stored as data.
3. Application case with status history.
4. Selected services for that case (the wizard / department-approval row).
5. Document slot attached to a case.
6. Fee demand and payment attempt, with the amount supplied by an approved schedule.
7. Query between officer and applicant.
8. Integration outbox for NSWS, payment, SMS, and locker, each behind a state adapter.

Everything else in the six applications is a state or department specialisation. The pilot generator in this factory implements item 1 and a thin case (investor application) plus a status list. It records items 2–8 as blueprint sections when the requirement text matches the catalogue. It does not emit Razorpay, Cashfree, NSWS, or another state's procedure names into the new project.

## Trace from this document into the factory

The same module keys are loaded by the factory from `knowledge-base/eodb-module-catalog.json`. If this document and that file disagree, this document is the narrative and the JSON is what the classifier executes. Update both together.
