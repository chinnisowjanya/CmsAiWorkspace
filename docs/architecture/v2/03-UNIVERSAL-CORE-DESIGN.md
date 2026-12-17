# 03 — Universal core design

Status: `IDomainPack`, `IDomainPackRegistry`, `UniversalKindAssessor`, `IDomainDetector`, filtered `IKnowledgeSearch`, and `IContextAssembler` are implemented. Domain discovery does not start generation. The technology-pack registry and the universal workflow are not. See [IMPLEMENTATION-STATUS.md](IMPLEMENTATION-STATUS.md).
Date: 16 December 2026.
Related: [02-SYSTEM-ARCHITECTURE.md](02-SYSTEM-ARCHITECTURE.md), [12-API-AND-MCP-CONTRACTS.md](12-API-AND-MCP-CONTRACTS.md).

The universal core is the set of services that stay in the existing host and do not encode an industry. Phase 1 added `IDomainPack` and `IDomainPackRegistry`. EODB types still exist and the pilot still calls `IModuleCatalog` directly. The core calls a pack. It does not switch on industry name.

## Responsibilities

| Responsibility | Core service | Current type to reuse |
|---|---|---|
| File extraction | `IDocumentIntelligence` | `DocumentExtractor` |
| Explicit statement extraction | `IRequirementExtractor` | `RequirementTextExtractor` |
| Universal kind tagging | `UniversalKindAssessor` | Implemented as a static assessor. `RequirementPipeline.Classify` remains the pilot string and is not the kind |
| Domain detection | `IDomainDetector` | Implemented. `Assess` reads evidence text. It does not start generation |
| Pack selection | `IDomainPackRegistry` | New. Today `ModuleCatalog` is the only catalogue |
| Trace links | `IFactoryStore` requirement methods | `TraceLink`, `SaveRequirementsAsync` |
| Hybrid retrieval | `IKnowledgeSearch` | `HybridKnowledgeSearch`, with filters added |
| Context bundle | `IContextAssembler` | New. Replaces ad hoc queries in `AgentRuntime` |
| Model call | `IAIModelProvider.GenerateAsync` | `ResilientModelProvider` |
| Task lifecycle | `IOrchestrator` | `Orchestrator`, `TaskStateMachine`, `TaskBatches` |
| Agent execution | `IAgentRuntime` | `AgentRuntime` switch, extended for `domain-discovery` |
| Architecture plan | `IArchitecturePlanner` | New. Pilot path keeps `ArchitectAsync` |
| Generation orchestration | `IGenerationOrchestrator` | New wrapper. Pilot path keeps `IProjectGenerator` |
| Validation report | `IValidationReporter` | New. Wraps `SqlSafety`, `SecretScan`, and `dotnet` runs |
| Audit and usage | `IFactoryStore` | `AuditEntry`, `AiUsageEntry`, `ApprovalRecord` |

## Service boundaries

All of these services are in-process. The API and MCP call them. Agents call them. Agents do not open files in reference repositories themselves; the indexer and search services do.

```text
EodbFactory.Api
  -> IOrchestrator
       -> IAgentRuntime
            -> IRequirementPipeline
            -> IDomainDetector
            -> IDomainPackRegistry
            -> IKnowledgeSearch
            -> IContextAssembler
            -> IArchitecturePlanner
            -> IGenerationOrchestrator
            -> IValidationReporter
            -> IAIModelProvider
```

`EodbFactory.DocumentIntelligence`, `EodbFactory.Knowledge`, and `EodbFactory.SourceIntelligence` stay separate projects so the host can keep the split ADR-001 describes. New interfaces live in `EodbFactory.Domain` next to the current contracts in `Contracts.cs`. Implementations live in the application assembly until a project split is justified by size. A split is not part of the first universal release.

## Proposed interfaces

These contracts are the target shape. `IDomainPack`, `IDomainPackRegistry`, and `IDomainDetector` are in the code. The running detector takes evidence items and returns a `DomainAssessment`. `ITechnologyPack`, `IContextAssembler`, `IArchitecturePlanner`, `IGenerationOrchestrator`, `IValidationReporter`, and `IUniversalRequirementClassifier` are not in the code.

```csharp
public interface IUniversalRequirementClassifier
{
    UniversalRequirementKind Classify(string text);
}

public enum UniversalRequirementKind
{
    Functional,
    NonFunctional,
    BusinessRule,
    Integration,
    Security,
    Data,
    Workflow,
    Unknown
}

public interface IDomainDetector
{
    DomainDetection Detect(DomainDetectionInput input);
}

public sealed class DomainDetection
{
    public string? DetectedDomainId { get; init; }
    public string? DetectedSubdomain { get; init; }
    public double Confidence { get; init; }
    public IReadOnlyList<DetectionEvidence> Evidence { get; init; } = [];
    public IReadOnlyList<DomainAlternative> Alternatives { get; init; } = [];
    public PackMatch PackMatch { get; init; }
    public bool ConfirmationRequired { get; init; }
}

public enum PackMatch
{
    Established,
    Provisional,
    None
}

public interface IDomainPackRegistry
{
    IDomainPack? Find(string domainId, string? version);
    IReadOnlyList<DomainPackManifest> List();
}

public interface IDomainPack
{
    DomainPackManifest Manifest { get; }
    IReadOnlyList<DomainModule> Modules { get; }
    DomainClassification? Classify(string text, DomainModule? best);
}

public interface ITechnologyPackRegistry
{
    ITechnologyPack? Find(string packId, string? version);
    IReadOnlyList<TechnologyPackManifest> List();
}

public interface ITechnologyPack
{
    TechnologyPackManifest Manifest { get; }
    Task<GenerationResult> GenerateAsync(GenerationRequest request, CancellationToken cancellationToken);
    IReadOnlyList<ValidationCommand> ValidationCommands { get; }
}

public interface IContextAssembler
{
    ContextBundle Assemble(ContextRequest request);
}

public interface IArchitecturePlanner
{
    ArchitectureBlueprint Plan(ArchitecturePlanningRequest request);
}

public interface IGenerationOrchestrator
{
    Task<string> GenerateAsync(Guid projectId, CancellationToken cancellationToken);
}

public interface IValidationReporter
{
    Task<ValidationReport> EvaluateAsync(Guid projectId, string? outputPath, CancellationToken cancellationToken);
}
```

`IAIModelProvider` stays:

```csharp
public interface IAIModelProvider
{
    string Name { get; }
    Task<AIResponse> GenerateAsync(AIRequest request, CancellationToken cancellationToken);
}
```

`AIRequest` may gain optional `Capability` and `ResponseSchema` later. The method signature stays. Structured business facts still come from tools (ADR-004). The model may add narrative. A missing capability uses the single configured provider.

## What the core is forbidden to contain

- The 13 EODB module keys and their keyword lists.
- The labels `common-eodb`, `state-specific`, `department-specific`, and `new-functionality`.
- Investor field lists, investor SQL, and the folder suffix `-EODB`.
- Searches hardcoded to `department approval investor registration common application form`.
- Product bans as business logic. The ban on naming TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, and TG Industries in generated output stays as a **security check** in the validation reporter, because those trees are on this machine. The EODB pack also states it as provenance policy. The core check does not depend on the selected domain.

`RequirementPipeline.Classify` still contains the pilot labels, including `non-functional` and `integration`. It stays on the pilot path. `UniversalKindAssessor` does not contain the EODB module keys or the four domain labels. `EodbDomainPack` owns the domain labels.

## Existing component reuse

| Current type | Core decision |
|---|---|
| `DocumentExtractor` | Retain. Domain-neutral |
| `RequirementTextExtractor` | Retain for explicit lines |
| `DeterministicEmbedding`, `HybridKnowledgeSearch` | Retain the algorithm. Add filters before scoring |
| `SourceCorpusIndexer`, `SecretRedactor`, `PathGuard` | Retain |
| `TaskStateMachine`, `TaskBatches`, `Orchestrator` | Retain. Register a second workflow beside the first |
| `ResilientModelProvider` and adapters | Retain |
| `JsonSchemaValidator` | Retain for required fields. Full JSON Schema is not required for v2.0 |
| `SqlSafety`, `SecretScan` | Retain as validation stages |
| `FactoryStore`, `FactoryDbContext` | Extend with new entities. Keep SQLite `EnsureCreated` until a migration story is approved |
| `ModuleCatalog` | Becomes the module source of the `eodb` pack. The core sees `IDomainPack` |
| `ProjectGenerator` | Remains the `dotnet` implementation of slice `investor-application` |
| `AgentRuntime` investor handlers | Remain bound to workflow `requirement-to-project` |
| `McpHost` | Retain the host. Tool names that say `eodb` resolve only when the confirmed domain is `eodb` |

## Completion conditions for the core

A core change is complete when:

- `dotnet test execution-plane/EodbFactory.slnx` passes, including `Requirement_run_waits_for_approval_then_generates_a_project`.
- A universal-path test with a non-EODB fixture does not persist module key `investor-registration`, `caf`, or `approval-routing`.
- No new NuGet dependency is added for a database, a message bus, or an embedding API.
- `AI:AllowExternalSourceTransmission` still defaults to false.

## Configuration that stays global

`appsettings.json` sections `Factory` and `AI` are platform configuration. They are not copied into a generated project.

Project-specific configuration (domain id, technology pack id, mode, jurisdiction, registered repository keys) is stored on the factory project. It is specified in [10-UNIVERSAL-DATA-MODEL.md](10-UNIVERSAL-DATA-MODEL.md). Today only name, state code, and state name exist on `FactoryProject`.
