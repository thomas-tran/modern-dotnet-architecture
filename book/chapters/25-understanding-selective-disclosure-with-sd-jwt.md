# Chapter 25. Understanding selective disclosure with SD-JWT

**Manuscript draft · Proposed design and exercise**

The training provider issues a synthetic credential that includes a course, a completion assertion, a validity date and an exam score. ServiceMind needs the first three business facts. The holder should be able to use the credential without submitting the score.

## The design

SD-JWT uses issuer-signed digests for selectively disclosable claims. A disclosure carries the value and material the verifier can use to compute the corresponding digest. The verifier checks it against the issuer's signed material. A holder can omit the score disclosure when presenting the training claim. The decision about which claims are disclosable has to be made at issuance.

Use the stable core `SdJwt.Net` package for the local RFC 9901 exercise. A token can still expose always-visible fields such as metadata and holder-binding information. Selective disclosure minimizes shared claim values. It does not guarantee unlinkability. See [RFC 9901](https://www.rfc-editor.org/rfc/rfc9901.html) and the [issuer, holder and verifier samples](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/tree/main/samples/SdJwt.Net.Samples).

## Follow the request

```mermaid
sequenceDiagram
    participant A as Issuer
    participant B as Holder
    participant C as ServiceMind verifier
    participant D as Eligibility policy
    A->>B: Issue signed credential and disclosures
    B->>B: Choose course, result and validity disclosures
    B->>C: Present selected claims with holder proof
    C->>C: Verify signature, structure and disclosed digests
    C->>D: Pass verified training result
```

*Figure 25.1. The holder selects disclosures before transmission. ServiceMind receives the selected evidence and required metadata.*

## Walk through the steps

1. **Define the claims.** Use synthetic values. Have the issuer attest that training was passed. The verifier cannot derive a passing grade from a hidden score.

2. **Choose what stays visible.** Make sensitive business claims selectively disclosable. Inspect decoded issuer metadata and identify remaining correlation risks.

3. **Present only the necessary fields.** Select course, pass assertion and validity. Include the holder-binding proof expected by the lab verifier.

4. **Verify the whole receipt.** Check trust, signature and binding as explained in Chapter 26. Inspect the verifier input and logs. A filtered screen alone cannot prove data minimisation.

5. **Pass an application result.** Convert validated claims to a compact evidence record. Publication messages and model prompts should carry only information their handlers need.

### Inspect what each party actually sees

| Data | Issuer at issuance | ServiceMind after this presentation |
| --- | --- | --- |
| Training completion assertion | Known | Disclosed |
| Course and validity | Known | Disclosed |
| Exam score | Known | Absent if selectively issued and not disclosed |
| Metadata needed for signature and holder verification | Present | Present as required |

This comparison concerns the bytes the verifier receives. A decoded view of the signed material and selected disclosures is a better demonstration than two UI screenshots alone. Record the result in the synthetic lab and keep raw production credentials outside logs.

## Exercise and expected evidence

Use synthetic known values for an exam score and employee number. Verify required training succeeds, then search the received presentation and test telemetry for the omitted values. Try issuing the score as an always-visible field and demonstrate why merely hiding it in the UI fails.

## Trade-offs and limits

The issuer can see the original claims. An intermediary might see anything a holder sends. Scope each disclosure to the purpose and use a trusted presentation channel. A production wallet and interoperability profile add requirements beyond this core exercise.

## Carry the decision forward

Chapter 26 binds the presentation to a specific authenticated session and request.

[Book contents](../CONTENTS.md) · [Previous · 24. Designing identity and authorisation boundaries](24-designing-identity-and-authorisation-boundaries.md) · [Next · 26. Verifying contractor credentials](26-verifying-contractor-credentials.md)
