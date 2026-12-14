# Single Window glossary used by this factory

Terms below are the ones the loaded applications actually use. A shared English name is not a shared implementation.

| Term | Meaning in the loaded systems |
|---|---|
| EODB | Ease of Doing Business. The policy frame, not a module name in code. |
| SWS | Single Window System. One portal that collects an investor application and routes it to departments. |
| CAF | Common Application Form. Nivesh Mitra reads it through `fun_get_cafdetails` in `CAFRepository.GetCFECAFDetails`. The function body is not in Git. |
| CFE | Consent to Establish. Present in TG-iPASS (`CfeApprovals`), Nivesh Mitra (`CFEController`), and Meghalaya (`CFEBAL`). |
| CFO | Consent to Operate. A sibling of CFE in TG-iPASS and Nivesh Mitra, not a status of the same record. |
| NOC | Department clearance sections (fire, forest, PCB, power, boiler, legal metrology). Not one reusable module. |
| LOC | In Nivesh Mitra, `LocInfrastructureProjectsIiepp2022Repository` is the Uttar Pradesh IIEPP 2022 scheme. It is not a letter-of-credit module. |
| NSWS | National Single Window System. Separate clients in TG-iPASS, Nivesh Mitra, and Meghalaya. |
| PreReg | Investor pre-registration in Meghalaya (`PreRegBAL`) and the registration module boundary in TG-iPASS. |
| Incentive | Subsidy application. TTAP's main product. Also present in TG-iPASS, Nivesh Mitra, and Meghalaya, with different screens. |
| SLC, SVC, COI | TTAP incentive committee stages. Not used by the other five applications. |
| Entity Locker | Meghalaya document locker (`EntityLocker`, `EntityLockerOAuth`). |
| DigiLocker | Used by Nivesh Mitra and TTAP. Related to Entity Locker, and a different client. |
| DIPC | TG Industries department committee agenda. Not an investor Single Window workflow. |
