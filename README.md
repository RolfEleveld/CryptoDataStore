# CryptoDataStore

CryptoDataStore turns files into a quantum-safe sealed object, protects that object with PAR2 recovery data, and lets the pieces live on open platforms or write-once media so the original can be reconstituted from any sufficient surviving set.

The normative rules are in [SPEC.md](SPEC.md). This README is an overview. If the two documents differ, the specification wins.

## What the system does

1. The packer builds an archive of the source files.
2. The sealer encrypts that archive with AES-256-GCM.
3. The key splitter divides the key material into Shamir shares. The default is 2-of-3. The family lockbox profile uses 3-of-4.
4. The share encoder writes each share as a `.cdskey` file and SHOULD also write a QR code with error correction level H.
5. Optional password mode wraps the data key with Argon2id and AES-256-GCM. Open then needs the threshold of shares and the password.
6. Optional document binding requires a frozen public document at open. That document is not a secret share.
7. Optional steganography may hide an extra copy of a share. A durable share copy is still required.
8. The splitter cuts the sealed object into data volumes.
9. The recovery encoder builds a PAR2 set over those volumes, sized so the original can be rebuilt after the declared losses.
10. Volumes, PAR2 files, and a manifest can be dropped onto open platforms or write-once glass.
11. Later, the gatherer collects surviving pieces, the rebuilder repairs and checks them, the key gatherer recovers the data key, and the opener decrypts only after every check succeeds.

## Components

| Component | Job |
| --- | --- |
| Packer | Build the archive payload |
| Sealer | Encrypt and authenticate the payload |
| Key splitter | Split key material into Shamir shares |
| Share encoder | Write `.cdskey` files and QR shares |
| Document binder | Bind open to a frozen public document |
| Share concealer | Hide an optional extra copy of a share |
| Key gatherer | Collect threshold shares and recover key material |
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
| Key share (`.cdskey`) | Durable possession secret |
| QR share (`.png`) | Printable share with built-in recovery if the symbol is partly torn |
| Password | Optional secret the user knows |
| Frozen public document | Optional binding input. Exact bytes must still exist |
| Concealed share | Optional hidden copy of a share |
| PAR2 recovery set | Restores missing or damaged volumes |
| Manifest (`.cdsman`) | Non-secret map of one survival set |
| SHA-256 | Confirms the rebuilt sealed bytes |
| AES-GCM authentication | Proves the opened payload is the payload that was sealed |
| Ledger | Records where things are, the share threshold, and whether a password or document is required |

## Key custody

The data key is not kept as one unprotected file by default. It is split so that any 2 of 3 shares can rebuild it, while 1 share reveals nothing.

QR level H can recover a share after partial damage to the printed symbol. Shamir spare shares recover the key after a whole share is lost. Those are separate recovery layers.

## Family lockbox

A personal custody case is included as a PowerShell sample. Four family members each receive one partial key. If one member is not around, the three remaining members unite their shares and unlock the lockbox. The lockbox contains the other keys.

```powershell
pwsh -File .\samples\FamilyLockbox.ps1
```

The sample creates a 3-of-4 lockbox, opens it with three shares, and checks that two shares fail closed.

A known public document can be required at open if its bytes are frozen and hashed. Anyone who can fetch that public document still needs the threshold of secret shares. Steganography can hide a share in a PNG. It is concealment only. The durable `.cdskey` share remains required.

## Verification ladder

After gather and any repair, three checks run in order:

1. PAR2 CRC32 and MD5 decide which slices are intact and whether repair succeeded.
2. SHA-256 confirms the reassembled sealed object.
3. AES-GCM proves the opened files.

Share recovery happens before decryption: QR decode, share checksum, Shamir combine, optional document unmask, optional password unwrap.

PAR2 already checks completeness after reconstitution for accidental damage. SHA-256 and AES-GCM remain the higher proofs.

## Quantum-safe storage

Version 1 uses AES-256-GCM and SHA-256 for stored objects. Secret shares stay in the user's custody. Open platforms may hold ciphertext volumes and recovery data. They do not hold secret shares.

## Survival and glass

The default survival policy is rebuild after loss of any one failure domain, such as one platform or one glass plate. Data volumes and the recovery material needed to replace them are stored apart. Write-once media use the same volumes: a generation is written once, and a broken plate is treated as missing slices.

## PowerShell module

The implementation lives in [`powershell/CryptoDataStore`](powershell/CryptoDataStore). It requires PowerShell 7.

```powershell
Import-Module .\powershell\CryptoDataStore\CryptoDataStore.psd1

Protect-CdsArchive -Path .\notes.txt -OutputDirectory .\out
Unprotect-CdsArchive -ManifestPath .\out\*.cdsman -SharePath .\out\*.cdskey -OutputDirectory .\opened
```

Component functions include:

| Function | Component |
| --- | --- |
| `New-CdsPayload` | Packer |
| `Protect-CdsObject` | Sealer |
| `Split-CdsKeyMaterial` | Key splitter |
| `Export-CdsShare` | Share encoder |
| `ConvertTo-CdsQrShare` | Share encoder |
| `ConvertFrom-CdsQrShare` | Share encoder |
| `Protect-CdsDocumentBinding` | Document binder |
| `Hide-CdsShare` | Share concealer |
| `Find-CdsShare` | Share concealer |
| `Get-CdsKeyMaterial` | Key gatherer |
| `Split-CdsSealedObject` | Splitter |
| `New-CdsRecoverySet` | Recovery encoder |
| `Repair-CdsSurvivalSet` | Rebuilder |
| `Unprotect-CdsObject` | Opener |
| `Update-CdsLedger` | Ledger |
| `Protect-CdsArchive` | Seal pipeline |
| `Unprotect-CdsArchive` | Open pipeline |

## Custody

The user is responsible for keeping and backing up key shares, passwords, any required frozen document, and the ledger. The software is responsible for generating unique container identifiers, data keys, salts, and nonces, creating a survival set and share set that meet the declared policies, using the algorithms in the specification, and failing closed when a check fails.

The ledger stores locations, hashes, the share threshold, and password or document flags. It can store a password hint or a document citation. It must never store a data key, a share payload, or a password.

Each sealed object gets a new data key and a new share set. A password used in password mode must be unique to that object.

## Status

The repository holds the specification, a PowerShell 7 module that implements the component functions, and the family lockbox sample. Build the core library before importing the module:

```powershell
dotnet build .\src\CryptoDataStore.Core\CryptoDataStore.Core.csproj -c Release
Import-Module .\powershell\CryptoDataStore\CryptoDataStore.psd1
```

## License

This project is licensed under the MIT License. See [LICENSE](LICENSE).

## References

- [SPEC.md](SPEC.md)
- Reed-Solomon: http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html
- Reed-Solomon RAID: http://web.eecs.utk.edu/~jplank/plank/papers/SPE-9-97.html
- PAR2: https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html
- PAR3: https://parchive.github.io/doc/Parity_Volume_Set_Specification_v3.0.html
- QR Code: ISO/IEC 18004
