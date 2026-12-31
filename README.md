# CryptoDataStore

CryptoDataStore turns files into a quantum-safe sealed object, protects that object with PAR2 recovery data, and lets the pieces live on open platforms or write-once media so the original can be reconstituted from any sufficient surviving set.

The normative rules are in [SPEC.md](SPEC.md). This README is an overview. If the two documents differ, the specification wins.

## What the system does

1. The packer builds an archive of the source files.
2. The sealer encrypts that archive with AES-256-GCM and writes a matching `.cdskey` file.
3. Optional password mode wraps the data key with Argon2id and AES-256-GCM. Open then needs both the key file and the password.
4. The splitter cuts the sealed object into data volumes.
5. The recovery encoder builds a PAR2 set over those volumes, sized so the original can be rebuilt after the declared losses.
6. Volumes, PAR2 files, and a manifest can be dropped onto open platforms or write-once glass.
7. Later, the gatherer collects surviving pieces, the rebuilder repairs and checks them, and the opener decrypts only after every check succeeds.

## Components

| Component | Job |
| --- | --- |
| Packer | Build the archive payload |
| Sealer | Encrypt, authenticate, and write the key file |
| Splitter | Cut the sealed object into droppable data volumes |
| Recovery encoder | Create the PAR2 recovery set |
| Placement | Record where each piece lives |
| Gatherer | Collect surviving pieces from any listed place |
| Rebuilder | PAR2-repair and verify the sealed bytes |
| Opener | Authenticate, decrypt, and unpack |
| Ledger | Record identifiers, locations, and non-secret indicators |

## What each part is for

| Part | Role |
| --- | --- |
| Sealed object (`.cds`) | Encrypted payload, reassembled only when opening |
| Data volumes | Public pieces of the sealed object |
| Key file (`.cdskey`) | Secret the user possesses |
| Password | Optional secret the user knows |
| PAR2 recovery set | Restores missing or damaged volumes |
| Manifest (`.cdsman`) | Non-secret map of one survival set |
| SHA-256 | Confirms the rebuilt sealed bytes |
| AES-GCM authentication | Proves the opened payload is the payload that was sealed |
| Ledger | Records where things are, and whether a password is required |

## Verification ladder

After gather and any repair, three checks run in order:

1. PAR2 CRC32 and MD5 decide which slices are intact and whether repair succeeded.
2. SHA-256 confirms the reassembled sealed object.
3. AES-GCM proves the opened files.

PAR2 already checks completeness after reconstitution for accidental damage. SHA-256 and AES-GCM remain the higher proofs. A CRC-style check belongs in the recovery layer. It does not replace authenticated decryption.

## Quantum-safe storage

Version 1 uses AES-256-GCM and SHA-256 for stored objects. Key files stay in the user's custody. Open platforms may hold ciphertext volumes and recovery data. They do not hold the key file.

## Survival and glass

The default survival policy is rebuild after loss of any one failure domain, such as one platform or one glass plate. Data volumes and the recovery material needed to replace them are stored apart. Write-once media use the same volumes: a generation is written once, and a broken plate is treated as missing slices.

## Custody

The user is responsible for keeping and backing up key files, passwords, and the ledger. The software is responsible for generating unique container identifiers, data keys, salts, and nonces, creating a survival set that meets the declared policy, using the algorithms in the specification, and failing closed when a check fails.

The ledger stores locations, hashes, and a password-required flag. It can store a password hint. It must never store a data key or a password.

Each sealed object gets a new data key and a new key file. A password used in password mode must be unique to that object.

## Status

This repository currently holds the specification. There is no implementation yet.

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE).

## References

- [SPEC.md](SPEC.md)
- Reed-Solomon: http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html
- Reed-Solomon RAID: http://web.eecs.utk.edu/~jplank/plank/papers/SPE-9-97.html
- PAR2: https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html
- PAR3: https://parchive.github.io/doc/Parity_Volume_Set_Specification_v3.0.html
