# How the domain objects relate

Observed relationships, not a generated database of every state:

```text
Investor
  └── Application case (CFE, CFO, incentive, or renewal — these are different cases)
        ├── Selected services / departments
        ├── Questionnaire answers (CAF)
        ├── Document slots
        ├── Fee demand (schedule is state data; none is copied)
        ├── Payment attempt
        ├── Query raised by an officer
        └── Status
Department catalogue
  └── Services offered by that department
External system (NSWS, gateway, SMS, locker)
  └── Outbound message, not a column on the investor
```

TG-iPASS still keeps much of this inside SQL Server procedures called from `General.cs` and from `.aspx.cs` pages. Nivesh Mitra keeps CAF navigation in PostgreSQL functions called through Dapper. Meghalaya keeps it in SQL Server procedures named by `CFEConstants`. The factory therefore stores a trace to the caller, and leaves the procedure body absent when Git does not contain it.

The pilot persists one `investor_application` row. It does not persist the rest of the tree.
