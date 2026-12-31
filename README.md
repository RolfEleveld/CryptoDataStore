# CryptoDataStore

CryptoDataStore seals files into an encrypted container that can be stored in plain sight. Opening a container requires the matching key file. A password can be required as a second factor. Detached recovery data can restore damaged container bytes after long-term storage.

The normative rules are in [SPEC.md](SPEC.md). This README is an overview. If the two documents differ, the specification wins.

## What the system does

1. The software builds an archive of the source files and seals it with AES-256-GCM.
2. Each container gets a new random data key and a matching `.cdskey` file.
3. Optional password mode wraps that data key with Argon2id and AES-256-GCM. Open then needs both the key file and the password.
4. Seal always writes a detached `.cdsrec` recovery set with Reed-Solomon data over the sealed container bytes.
5. The user keeps a ledger of locations and non-secret indicators.

## What each part is for

| Part | Role |
| --- | --- |
| Container (`.cds`) | Holds the encrypted payload |
| Key file (`.cdskey`) | Secret the user possesses |
| Password | Optional secret the user knows |
| Recovery set (`.cdsrec`) | Restores missing or damaged container bytes |
| AES-GCM authentication | Proves the opened payload is the payload that was sealed |
| Ledger | Records where things are, and whether a password is required |

Recovery data repairs bytes. Authentication proves correctness. A repaired container still has to pass authenticated decryption before any file is written.

## Custody

The user is responsible for keeping and backing up key files, passwords, and the ledger. The software is responsible for generating unique container identifiers, data keys, salts, and nonces, using the algorithms in the specification, and failing closed when a check fails.

The ledger stores locations, hashes, and a password-required flag. It can store a password hint. It must never store a data key or a password.

Each container gets a new data key and a new key file. A password used in password mode must be unique to that container.

## Storage

- Containers and recovery sets may be stored on untrusted hosts.
- Key files must be stored separately from containers.
- In password mode, the password must be kept separately from the key file.
- Recovery data is computed over ciphertext, so it can sit with the container. At least one extra copy, stored apart from the container, improves durability.

## Status

This repository currently holds the specification. There is no implementation yet.

## References

- [SPEC.md](SPEC.md)
- Reed-Solomon: http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html
- Reed-Solomon RAID: http://web.eecs.utk.edu/~jplank/plank/papers/SPE-9-97.html
- PAR2: https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html
- PAR3: https://parchive.github.io/doc/Parity_Volume_Set_Specification_v3.0.html
