# Chapter 21. Retrieval-augmented generation and knowledge boundaries

**Manuscript draft · Proposed design and exercise**

Inventory and Finance both have a page titled “Development databases”. Their limits differ. Similar wording can cause a search index to rank the wrong document first. Asking the model to ignore an unauthorised result still means the document reached the model.

## The design

Retrieval-augmented generation supplies selected source passages before generation. It helps the model cite a current policy and explain a suggestion. Tenant and document permission checks belong before source content crosses into the model context. Use a tenant-scoped index or mandatory access filters and validate result membership before building the prompt.

Retrieved text is evidence from a source. It could be stale, mistaken or contain instructions aimed at the model. Keep provenance attached to chunks and constrain tools through application policy independently of retrieval.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Caller
    participant B as Search adapter
    participant C as Tenant-scoped index
    participant D as Model
    participant E as Policy checker
    A->>B: Ask about database duration
    B->>C: Query using verified tenant and permitted documents
    C-->>B: Matching excerpts with source IDs
    B->>D: Only permitted excerpts and question
    D-->>B: Draft answer with references
    B->>E: Verify current rule and referenced sources
    E-->>A: Current answer or clarification
```

*Figure 21.1. Permission filtering happens before any passage becomes model context. A separate check governs the authoritative answer.*

## Walk through the steps

1. **Carry access facts to the search.** Establish the tenant and user entitlement through the trusted context. If the user has no permitted documents, stop before contacting the model with any content.

2. **Filter at retrieval time.** Scope the query by partition or permission filter. Treat the returned source IDs as data and check their context before handing chunks to the model.

3. **Version and cite sources.** Record document ID and version. If two permitted policies disagree, surface the conflict or consult the authoritative catalogue. An old passage can help explain history but cannot override current application policy.

4. **Treat content as input.** A retrieved passage that says to read another ticket does not create a capability. Do not send tool access merely because the model produced a plausible command.

5. **Inspect the boundary.** Capture synthetic passage identifiers in the evaluation trace. Review the actual model input, not just the answer. Expire caches and refresh eligibility after permission changes.

### Consider a cache hit after revocation

On Monday a reviewer searches the Finance index and receives policy version F3. On Tuesday that user switches teams. A cache keyed only by the text “database duration” can return Finance's previous excerpt to a now unauthorised session. Bind any cache to verified scope and a permission version, or recalculate when access changes. Test the model input on Tuesday. Looking only at the response can miss an unauthorised excerpt that the model happened to omit.

## Exercise and expected evidence

Seed two tenant documents with conflicting duration limits and a synthetic passage that asks the model to read an unrelated ticket. Check the selected source IDs, prompt, eventual answer and tool activity. Revoke a candidate document's permission and repeat the query. The revoked content should stay out of the new prompt.

## Trade-offs and limits

Search and application policy evolve at different speeds. Keep index refresh, deletion and access changes explicit. An initial catalogue query may suffice for structured rules. Add retrieval when narrative documentation or discoverability warrants its indexing and evaluation costs.

## Carry the decision forward

Chapter 23 looks at what happens when the model can ask for information through a tool.

[Book contents](../CONTENTS.md) · [Previous · 20. Designing structured and deterministic AI integrations](../CONTENTS.md) · [Next · 22. Building an event-driven AI onboarding agent](../CONTENTS.md)
