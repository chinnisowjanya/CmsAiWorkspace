namespace EodbFactory.DomainDiscovery;

public sealed class DomainSignal
{
    public string Phrase { get; init; } = "";
    public bool Strong { get; init; }
    public string? Subdomain { get; init; }
}

public sealed class DomainSignalProfile
{
    public string DomainId { get; init; } = "";
    public string DisplayName { get; init; } = "";
    public IReadOnlyList<DomainSignal> Signals { get; init; } = [];
}

public static class DomainSignalCatalog
{
    public const double StrongWeight = 0.40;
    public const double WeakWeight = 0.12;

    public static IReadOnlyList<DomainSignalProfile> Profiles { get; } =
    [
        new()
        {
            DomainId = "eodb",
            DisplayName = "Ease of Doing Business",
            Signals =
            [
                new() { Phrase = "single-window", Strong = true, Subdomain = "single-window" },
                new() { Phrase = "single window", Strong = true, Subdomain = "single-window" },
                new() { Phrase = "ease of doing business", Strong = true, Subdomain = "single-window" },
                new() { Phrase = "investor shall register", Strong = true, Subdomain = "investor-registration" },
                new() { Phrase = "investor registration", Strong = true, Subdomain = "investor-registration" },
                new() { Phrase = "common application form", Strong = true, Subdomain = "caf" },
                new() { Phrase = "department-wise approval", Strong = true, Subdomain = "approval-routing" },
                new() { Phrase = "approval routing", Strong = true, Subdomain = "approval-routing" },
                new() { Phrase = "road cutting permission", Strong = true, Subdomain = "road-cutting" },
                new() { Phrase = "clearance", Strong = false },
                new() { Phrase = "investor", Strong = false }
            ]
        },
        new()
        {
            DomainId = "banking",
            DisplayName = "Banking",
            Signals =
            [
                new() { Phrase = "loan management", Strong = true, Subdomain = "lending" },
                new() { Phrase = "loan account", Strong = true, Subdomain = "lending" },
                new() { Phrase = "loan application", Strong = true, Subdomain = "lending" },
                new() { Phrase = "savings account", Strong = true, Subdomain = "deposits" },
                new() { Phrase = "current account", Strong = true, Subdomain = "deposits" },
                new() { Phrase = "account opening", Strong = true, Subdomain = "deposits" },
                new() { Phrase = "kyc verification", Strong = true, Subdomain = "kyc" },
                new() { Phrase = "fund transfer", Strong = true, Subdomain = "payments" },
                new() { Phrase = "beneficiary registration", Strong = true, Subdomain = "payments" },
                new() { Phrase = "credit facility", Strong = true, Subdomain = "credit" },
                new() { Phrase = "mortgage account", Strong = true, Subdomain = "credit" },
                new() { Phrase = "borrower", Strong = false },
                new() { Phrase = "overdraft", Strong = false }
            ]
        },
        new()
        {
            DomainId = "healthcare",
            DisplayName = "Healthcare",
            Signals =
            [
                new() { Phrase = "patient records", Strong = true, Subdomain = "patient-records" },
                new() { Phrase = "patient record", Strong = true, Subdomain = "patient-records" },
                new() { Phrase = "patient registration", Strong = true, Subdomain = "patient-records" },
                new() { Phrase = "hospital management", Strong = true, Subdomain = "hospital-administration" },
                new() { Phrase = "clinical encounter", Strong = true, Subdomain = "clinical-operations" },
                new() { Phrase = "admission and discharge", Strong = true, Subdomain = "clinical-operations" },
                new() { Phrase = "hospital admission", Strong = true, Subdomain = "clinical-operations" },
                new() { Phrase = "prescription management", Strong = true, Subdomain = "pharmacy" },
                new() { Phrase = "laboratory results", Strong = true, Subdomain = "laboratory" },
                new() { Phrase = "laboratory result", Strong = true, Subdomain = "laboratory" },
                new() { Phrase = "patient", Strong = false },
                new() { Phrase = "inpatient", Strong = false }
            ]
        },
        new()
        {
            DomainId = "erp",
            DisplayName = "Enterprise resource planning",
            Signals =
            [
                new() { Phrase = "enterprise resource planning", Strong = true, Subdomain = "planning" },
                new() { Phrase = "general ledger", Strong = true, Subdomain = "finance" },
                new() { Phrase = "chart of accounts", Strong = true, Subdomain = "finance" },
                new() { Phrase = "procure to pay", Strong = true, Subdomain = "operations" },
                new() { Phrase = "procure-to-pay", Strong = true, Subdomain = "operations" },
                new() { Phrase = "order to cash", Strong = true, Subdomain = "operations" },
                new() { Phrase = "purchase order", Strong = true, Subdomain = "procurement" },
                new() { Phrase = "goods receipt", Strong = true, Subdomain = "inventory" },
                new() { Phrase = "inventory movement", Strong = true, Subdomain = "inventory" },
                new() { Phrase = "ledger", Strong = false },
                new() { Phrase = "cost center", Strong = false }
            ]
        },
        new()
        {
            DomainId = "education",
            DisplayName = "Education",
            Signals =
            [
                new() { Phrase = "university admission", Strong = true, Subdomain = "admissions" },
                new() { Phrase = "examination system", Strong = true, Subdomain = "examinations" },
                new() { Phrase = "exam schedule", Strong = true, Subdomain = "examinations" },
                new() { Phrase = "student enrollment", Strong = true, Subdomain = "enrollment" },
                new() { Phrase = "course registration", Strong = true, Subdomain = "enrollment" },
                new() { Phrase = "student", Strong = false },
                new() { Phrase = "semester", Strong = false }
            ]
        },
        new()
        {
            DomainId = "logistics",
            DisplayName = "Logistics",
            Signals =
            [
                new() { Phrase = "shipment tracking", Strong = true, Subdomain = "tracking" },
                new() { Phrase = "consignment tracking", Strong = true, Subdomain = "tracking" },
                new() { Phrase = "bill of lading", Strong = true, Subdomain = "freight" },
                new() { Phrase = "freight forwarding", Strong = true, Subdomain = "freight" },
                new() { Phrase = "warehouse dispatch", Strong = true, Subdomain = "warehousing" },
                new() { Phrase = "consignment", Strong = false },
                new() { Phrase = "freight", Strong = false }
            ]
        }
    ];
}
