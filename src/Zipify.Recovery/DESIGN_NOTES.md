# Zipify.Recovery — design notes (read before extending this library)

## What this module is
A password-recovery tool **for archives the user owns or is authorized to access**.
It exists because people genuinely forget passwords on their own archives.

## How it works — and its honest limits
This engine recovers a password only by **guessing**: it generates candidate passwords
(from a dictionary, rules, or a brute-force mask) and asks the archive format whether each
one opens the archive. There is:

- **No decryption backdoor.** We do not weaken or bypass AES. There is no secret method.
- **No key extraction.** We never recover a password from the archive's ciphertext.

Consequently, **a strong AES-256 password is expected to be unrecoverable** in any practical
time. The UI and the exhaustion report must say this plainly rather than implying otherwise.
Success is realistic only for weak, short, or dictionary-based passwords.

## Hard constraints (enforced by code review)
1. **Fully offline / local.** This library makes **no network calls**. It never sends the
   archive, candidate passwords, a found password, or any session data anywhere. Do not add
   an HTTP client, telemetry, "cloud assist," or an auto-update hook here.
2. **Authorization gate lives in the UI.** The engine runs only after the App layer has
   recorded the user's one-time "I own / am authorized" acknowledgement. The engine itself
   does not decide authorization, but it is only ever wired up behind that gate.
3. **Verification goes through the normal archive services.** Candidates are tested with the
   same `IArchiveService` the archiver uses (via `IPasswordVerifier`); there is no special
   privileged path into encrypted data.
