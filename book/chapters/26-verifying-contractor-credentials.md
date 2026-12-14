# Chapter 26. Verifying contractor credentials

**Verification** checks whether received evidence satisfies protocol and application requirements. **Holder binding** associates a presentation with control of a key identified by the credential. A **nonce** is a fresh challenge used to bind a response to an intended interaction. An **audience** identifies the intended verifier.

A valid training assertion copied from another session is insufficient for ServiceMind. The verifier needs to establish the accepted issuer, integrity, intended presentation context and association with the signed-in contractor. The walkthrough follows those checks from the received presentation to the saved evidence receipt.

## Separate protocol and application questions

Protocol verification asks whether the signature and disclosures are valid, whether required key binding proves control of the expected key, and whether the proof covers the selected presentation under the expected challenge and audience.

Application verification asks whether that issuer and course are accepted, whether the subject corresponds to Daniel's account, whether the case revision still matches and whether the evidence remains timely.

RFC 9901 permits optional key binding. The ServiceMind exercise chooses to require it. That requirement is part of this verifier's policy. It is not a claim that every SD-JWT presentation universally requires the same profile. [Key binding and verification](https://www.rfc-editor.org/rfc/rfc9901.html#section-7.3)

## Store the expected context on the server

A challenge record associates a random nonce with authenticated tenant, account, case and revision, expected audience, expiry and unused status. The verifier obtains these expectations from its own record. The token cannot choose its own accepted audience or trusted issuer key.

A request identifier alone is inadequate. A nonce generated for Daniel's revision 2 must not establish evidence for a new revision or another signed-in account. A valid holder proof demonstrates key control. The approved mapping between that holder and the account establishes the business association.

Use a trusted mapping mechanism suited to the issuer relationship. Do not infer it from a display name or an unverified email string. The book's local exercise can seed fictional mappings explicitly.

## Follow the verification sequence

```mermaid
sequenceDiagram
    participant D as Daniel
    participant A as Authenticated endpoint
    participant S as Challenge store
    participant V as Protocol verifier
    D->>A: Request evidence challenge for current case
    A->>S: Save nonce, account, tenant and revision
    A-->>D: Required claims, nonce and audience
    D->>A: Selected presentation and holder proof
    A->>S: Load expected context
    A->>V: Verify using configured trust and expectations
    V-->>A: Return verified claims or failure
    A->>A: Check course and account when verification passes
    alt Protocol checks and application policy pass
        A->>S: Guard revision and unused challenge, then save receipt
        S-->>A: Committed or rejected
        A-->>D: Accepted only after commit
    else A protocol or application check fails
        A-->>D: Reject without saving a receipt
    end
```

*Figure 26.1. Cryptographic checks precede the local guarded write. The write protects one-time acceptance even if two presentations pass cryptographic verification concurrently.*

The key-binding proof covers the presentation through its specified hash. Verify that relationship rather than checking a detached signature alone. Altering which disclosures are presented must invalidate the bound proof under the expected protocol checks.

## Make challenge consumption atomic

Two identical requests can arrive at almost the same time. Both may pass signature checks while the challenge is still unused. A separate read followed by an unconditional update permits two acceptances.

Use a conditional update on unused, unexpired challenge state and expected account, tenant and revision. Insert the evidence receipt in that same transaction. Only one acceptance should commit. A failed evidence insert must leave the challenge usable according to the chosen rollback policy.

The evidence receipt contains the required result, verification time and validity/provenance references. Avoid storing the complete compact presentation in the case merely because it is easy to serialise.

## Test the verifier before testing acceptance

1. **Verify a correct presentation.** Use a recognised issuer, the selected claims, the expected challenge and audience, and a valid key proof.
2. **Change the verifier audience.** Keep the rest of the proof context valid for its intended receiver. Check that ServiceMind rejects it under its expected audience.
3. **Change a disclosure.** Require a digest or binding failure rather than accepting a modified claim.
4. **Use a different signed-in account.** A cryptographically valid credential can still fail the application’s account association.
5. **Inspect the result of each failure.** No receipt should be created. Keep the public response within the case’s visibility policy.

Those checks exercise distinct gates. Chapter 25’s digest illustration models one of them. The transaction experiment later in this chapter begins after successful protocol verification and tests one-time local acceptance.

## Maintain issuer trust over time

Trust configuration identifies accepted issuers, permitted algorithms and key-resolution rules. A token-supplied URL must not cause the verifier to fetch arbitrary trust material without policy. Key rotation needs overlap and retirement behaviour for credentials already in use.

Credential status and revocation policy depend on the chosen profile and issuer agreement. A valid signature at issuance does not establish that a claim remains acceptable forever. Define whether current status must be checked and how outages affect acceptance.

These operational requirements are separate from the core library's ability to parse and verify an SD-JWT. Select the exact package set according to the protocol profile needed, using the project's current maturity and examples. [SD-JWT .NET](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet)

## Diagnose a rejection without weakening validation

A common integration failure is an audience mismatch between the verifier's expected identifier and the value used in the holder proof. Investigate the configured values and challenge record. Do not “fix” it by accepting every audience.

A nonce mismatch can indicate a stale session, a replay or incorrect challenge selection. Expired evidence can indicate clock configuration or simply a genuinely old credential. Preserve classified synthetic diagnostics while keeping production failure responses proportionate.

When key rotation occurs, determine which trusted key set applies to an existing credential. A token's claimed issuer is an input to policy, not permission to fetch any URL embedded in its header.

## Bind the challenge to a purpose

A challenge for verifying training on R84 should not be reusable to change account settings or establish a broader grant. Record the intended operation and requested evidence alongside account and revision.

The presentation channel also matters. Authenticate the application interaction and protect transport according to the deployment's requirements. Holder binding helps with the proof's context, but it does not by itself supply every property of a secure application session.

For the local lab, make the synthetic accounts, trusted keys and expected verifier identifier explicit in setup. That lets a reader reproduce a wrong-account or wrong-audience failure without guessing what trust configuration the example silently assumed.

## Walk a presentation through independent gates

Verification is easier to explain as a series of gates whose results are not interchangeable. The endpoint first establishes the authenticated account and its permission to present evidence for the case. The server loads its own challenge expectations. The protocol verifier checks accepted algorithms, issuer signature, disclosure integrity and the required key-binding relationship.

Only verified claims enter the business gate. That gate checks course meaning, accepted issuer, holder-to-account association and validity. It must also preserve the current case revision and one-time challenge use at the local acceptance boundary.

A signature failure and a wrong-account failure therefore have different internal causes. Both may produce a suitably limited public rejection. Classified diagnostics let the operator repair configuration without weakening another gate.

## Model the one-time write with ordinary database operations

The following transaction shape is illustrative SQL. It is a design specification for the future persistence adapter. Parameter values come from the authenticated context and verified challenge record. The exact time function and locking behaviour must be qualified against that adapter.

```sql
BEGIN;

UPDATE evidence_challenges
SET used = TRUE
WHERE nonce = :nonce
  AND tenant_id = :tenant
  AND account_id = :account
  AND request_id = :request
  AND review_revision = :revision
  AND used = FALSE
  AND expires_at > :acceptance_time;

-- Continue only when exactly one challenge row was updated.
-- Guard the current case revision and accepted case state as well.
-- Insert the minimal evidence receipt in this same transaction.

COMMIT;
```

The row-count condition is part of the algorithm. Executing the update and ignoring zero affected rows removes the one-time guarantee. The adapter must also protect the current case while inserting evidence, using a conditional write or appropriate locking in the same transaction.

The acceptance time must reflect the promised boundary. If code captures a timestamp before waiting on a lock and checks it much later, an expired challenge could be accepted. Choose and test the clock and locking protocol. A comment saying that a check occurred is weaker than a test in which expiry passes during the wait.

## Work two verified requests through the transaction

1. **Issue one challenge.** Bind it to Daniel, Inventory, R84 and revision 2, with a short synthetic expiry.
2. **Prepare two identical verified submissions.** Both can legitimately pass cryptographic checks before either write commits.
3. **Accept the first submission.** Require one challenge consumption and one evidence receipt.
4. **Attempt the second acceptance.** Its unused condition must fail. Require no additional receipt.
5. **Repeat with an inserted failure.** Force receipt insertion to fail after the conditional update. Verify rollback leaves no accepted receipt and does not falsely consume the challenge.
6. **Change the case revision.** A challenge for revision 2 must not establish evidence for revision 3.
7. **Cross the expiry boundary.** Delay acceptance until after expiry and require rejection.

These are acceptance cases for the real adapter. The earlier digest calculation establishes none of them. Recording that distinction helps readers connect protocol correctness to business consistency.

## Define trust configuration as reviewed application input

An issuer identifier, allowed algorithms, trusted keys, course vocabulary and accepted proof requirements form the verifier's configuration. A token cannot broaden those requirements by requesting a different algorithm or supplying a convenient key.

Key rotation needs a rule for existing credentials and retained challenges. An issuer outage needs a rule for status checks where the chosen profile requires them. A library upgrade needs regression fixtures for valid, malformed, replayed and context-mismatched presentations.

The resulting integration is useful because it reduces collected personal data while preserving explicit evidence. Its complexity is justified for external portable training. A first-party directory remains a credible simpler source when the organisation already owns the assertion.

## Run the guarded persistence boundary

Save the listing as `challenge_acceptance.py` and run `python challenge_acceptance.py` with Python 3. It uses an in-memory SQLite database. The examples treat cryptographic verification as a completed upstream decision. Every asserted outcome concerns only local acceptance of a synthetic verified presentation.

```python
import sqlite3

db = sqlite3.connect(":memory:")
db.executescript("""
CREATE TABLE cases (id TEXT PRIMARY KEY, revision INTEGER NOT NULL);
INSERT INTO cases VALUES ('R84', 2);
CREATE TABLE challenges (
    nonce TEXT PRIMARY KEY, account TEXT NOT NULL, revision INTEGER NOT NULL,
    expires INTEGER NOT NULL, used INTEGER NOT NULL DEFAULT 0
);
INSERT INTO challenges (nonce, account, revision, expires)
VALUES ('fixture-a', 'Daniel', 2, 100), ('fixture-b', 'Daniel', 2, 100);
CREATE TABLE receipts (nonce TEXT PRIMARY KEY, case_id TEXT NOT NULL);
""")


def accept(nonce, account, now, fail_receipt=False):
    with db:
        updated = db.execute("""
            UPDATE challenges SET used = 1
            WHERE nonce = ? AND account = ? AND used = 0 AND expires > ?
                AND revision = (SELECT revision FROM cases WHERE id = 'R84')
        """, (nonce, account, now))
        if updated.rowcount != 1:
            return False
        if fail_receipt:
            raise RuntimeError("synthetic receipt write failure")
        db.execute("INSERT INTO receipts VALUES (?, 'R84')", (nonce,))
        return True


assert not accept("fixture-a", "DifferentAccount", 99)
assert not accept("fixture-a", "Daniel", 100)
try:
    accept("fixture-a", "Daniel", 99, fail_receipt=True)
except RuntimeError:
    pass
else:
    raise AssertionError("Expected a rolled-back write")
assert accept("fixture-a", "Daniel", 99)
assert not accept("fixture-a", "Daniel", 99)

with db:
    db.execute("UPDATE cases SET revision = 3 WHERE id = 'R84'")
assert not accept("fixture-b", "Daniel", 99)
assert db.execute("SELECT nonce FROM receipts").fetchall() == [("fixture-a",)]
print("One receipt. Wrong account, expiry, replay and stale revision rejected.")
db.close()
```

The first failure changes only the account. The second evaluates the exact expiry boundary. The forced exception occurs after consumption and before receipt insertion. Exiting the database transaction with an exception rolls back consumption, so the next correct call succeeds. The replay then affects zero rows. Editing the case invalidates the remaining challenge, leaving one receipt.

This listing fixes the case and uses relative test instants. The reference verifier binds tenant, authenticated account, case, revision, purpose and expected proof before the guarded write. Repeat the race with independent connections and the chosen PostgreSQL transaction design when qualifying the real adapter.

## Exercise and worked reasoning

Create two synthetic accounts with similar display names and separate holder keys. Present the second account's credential while authenticated as Daniel. Signature and holder proof may both succeed. Application association must still fail.

Then let a valid proof pass immediately before its challenge expires, delaying the write until after expiry. The conditional consumption must evaluate the relevant time at the acceptance boundary. Record the test clock and expected result. Chapter 27 carries that evidence into approval and delayed execution.

[Book contents](../CONTENTS.md) · [Previous chapter](25-understanding-selective-disclosure-with-sd-jwt.md) · [Next chapter](27-integrating-verifiable-evidence-into-business-workflows.md)
