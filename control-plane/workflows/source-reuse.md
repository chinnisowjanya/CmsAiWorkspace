# Source reuse

1. Search the index. Hits are labelled `origin: index` and include project key, relative path, symbol, line range, and the git commit stored on the manifest.
2. Search the catalogue. Hits are labelled `origin: catalog`. The snippet is the discovery note, not a method body.
3. A state-specific match is cited and not copied.
4. Generated projects do not project-reference TG-iPASS, Nivesh Mitra, Meghalaya, TTAP, or TG Industries.

Files over 1 MB, including TG-iPASS `General.cs`, are indexed as signatures. The indexer skips `bin`, `obj`, `packages`, `node_modules`, `.git`, upload folders, and `ErrorLog`. It does not modify the source tree.

Indexing is opt-in through `POST /api/source-projects/index`. Catalogue search works before any index exists.
