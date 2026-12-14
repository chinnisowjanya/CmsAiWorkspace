# State-specific behaviour that must stay out of the common engine

| Variation | Application | Why it is not common |
|---|---|---|
| Road cutting and parking, SARAL | Meghalaya | Procedure scripts under `MeghalayaUIP/Scripts` describe a local PWD/SDO flow. Catalogue key `road-cutting`, commonality `state-specific`. |
| Films / Film Bandu | Meghalaya | `FILMSBAL` and a films FRS PDF. Not present as the same product elsewhere. |
| Coal, alcohol, raw material, DIPC | TG Industries | Officer workflows in `Department/`. This site is not an investor Single Window. |
| SLC, SVC, COI | TTAP | Incentive committee stages. |
| IIEPP 2022 LOC repository | Nivesh Mitra | A named Uttar Pradesh scheme. |
| UPPCL | Nivesh Mitra | Power-department integration for Uttar Pradesh. |
| Entity Locker | Meghalaya | Not the DigiLocker clients in Nivesh Mitra and TTAP. |
| `General.cs` procedure façade | TG-iPASS | About 1,206 methods and direct stored-procedure calls. The .NET 10 modules wrap it. The façade is not a template. |
| One controller per department or scheme | Nivesh Mitra MVC | A growth pattern in `UPSWS.Application`, not the target shape. |

Classification treats a catalogue match whose commonality is `state-specific` as `state-specific`. The factory cites the path and does not copy the procedure.
