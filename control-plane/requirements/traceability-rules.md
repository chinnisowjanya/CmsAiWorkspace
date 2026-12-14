# Traceability

Each extracted sentence becomes `REQ-{STATECODE}-{0001}`.

When the sentence says shall or must, the pipeline also records `BR-{requirement key}` and `TC-{requirement key}`.

When a catalogue module matches, each of that module's sources is a trace link: project key, path, symbol. Those links are notes from discovery. They are not method bodies.

The generated pilot writes `docs/blueprint.json` and `docs/provenance.json`. The only generated test today is the investor-name rule in the new solution. Trace ids are stored on the factory run; they are not yet emitted as one test method per requirement.

A requirement with no catalogue match is a gap. The blueprint lists the gap text. The generator does not fill it.
