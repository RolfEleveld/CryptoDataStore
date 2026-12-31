# CryptoDataStore Specification

Status: draft  
Format version: 1  
This document is normative. `README.md` is an overview only. If the two differ, this specification wins.

The key words MUST, MUST NOT, SHOULD, SHOULD NOT, and MAY are to be interpreted as described in RFC 2119.

## 1. Purpose

CryptoDataStore turns files into a quantum-safe sealed object, protects that object with PAR2 recovery data, and lets the pieces live on open platforms or write-once media so the original can be reconstituted from any sufficient surviving set.

A matching key file, and optionally a password, are required to open the reconstituted object. After any repair, authenticated decryption is the proof that the opened files are the files that were sealed.

## 2. Scope

### 2.1 In scope

- Pack one or more files into a versioned payload
- Seal the payload with AES-256-GCM
- Protect the sealed bytes with a PAR2 recovery set
- Split the sealed object and recovery output into droppable volumes
- Place volumes on open platforms or write-once media
- Gather surviving volumes, rebuild the sealed object, and open it
- Record locations and non-secret indicators in a user-owned ledger
- Fail closed on any cryptographic, format, recovery, or gather error

### 2.2 Out of scope for version 1

- Recovery of a lost key file or forgotten password
- Protection of a computer that is already compromised during seal or open
- Hiding the existence of stored volumes
- Multi-user sharing and key escrow
- Public-key encryption and recipient key wrapping
- Secure erasure of original plaintext
- PAR2 protection of unencrypted source files

Plaintext durability, if wanted, is a separate backup process. It is not part of this format.

## 3. Terms

| Term | Meaning |
| --- | --- |
| Payload | The archive of source files, optionally compressed, before encryption |
| Sealed object | Header, ciphertext, and authentication tag. File form: `.cds` |
| Key file | Secret file the user possesses. One key file belongs to one sealed object |
| Password | Optional secret the user knows. Used only to wrap the data key |
| Data key | Random 256-bit key that encrypts one sealed object |
| Data volume | One droppable piece of the sealed object |
| Recovery set | PAR2 index and recovery volumes computed over the data volumes |
| Survival set | The data volumes, recovery set, and manifest for one sealed object |
| Manifest | Non-secret inventory of one survival set |
| Ledger | User-owned inventory of survival sets, locations, and non-secret indicators |
| Failure domain | One platform, host, plate, or other place that can fail independently |
| Seal | Pack, encrypt, split, create PAR2 data, write the key file and manifest |
| Gather | Collect surviving volumes from recorded locations |
| Rebuild | PAR2-repair missing or damaged volumes and reassemble the sealed object |
| Open | Rebuild if needed, authenticate, decrypt, and extract files |
| Fail closed | Stop and emit no plaintext |

## 4. Components

A conforming system is built from these components. Each component MUST perform only the job named here.

| Component | Job |
| --- | --- |
| Packer | Turn source files into one archive payload |
| Sealer | Encrypt and authenticate the payload; write the key file |
| Splitter | Cut the sealed object into data volumes |
| Recovery encoder | Build a PAR2 set over the data volumes |
| Placement | Record where each volume, key file, manifest, and ledger copy lives |
| Gatherer | Collect surviving volumes from any listed place |
| Rebuilder | PAR2-repair, reassemble the sealed object, and verify SHA-256 |
| Opener | Authenticate, decrypt, and unpack |
| Ledger | Store identifiers, locations, hashes, and non-secret indicators |

Open platforms and glass media store opaque volumes. They MUST NOT be required to understand the payload, the key file, or the password.

## 5. Responsibilities

The user is responsible for:

- Custody and backup of key files
- Custody of passwords
- Custody and backup of the ledger
- Choosing failure domains for volumes, key files, and manifests
- Using a unique password for each password-protected sealed object

The software is responsible for:

- Generating unique container identifiers, data keys, salts, and nonces
- Using only the algorithms named in this specification
- Creating a survival set that meets the declared survival policy
- Authenticating every sealed object
- Refusing to open a sealed object when authentication fails
- Writing no data key and no password into the ledger, manifest, volumes, or recovery set

User custody of secrets does not permit the software to offer unauthenticated encryption, reused nonces, or silent success after a failed check.

## 6. Security and durability properties

A correct implementation MUST provide all of the following:

1. **Confidentiality.** Volume bytes, recovery bytes, manifest records, and ledger records MUST NOT reveal payload contents to a party that lacks the required secrets.
2. **Authenticity.** Open MUST succeed only if the sealed header, ciphertext, and tag authenticate under the data key.
3. **Possession.** Open MUST require the matching key file.
4. **Optional knowledge.** When password mode is used, open MUST also require the password.
5. **Durability.** Seal MUST create a survival set that can rebuild the sealed object after the declared volume losses.
6. **Completeness.** After rebuild, PAR2 checks, SHA-256, and AES-GCM MUST all succeed before any file is written.
7. **Fail-closed behaviour.** Wrong secrets, unknown format values, failed authentication, insufficient surviving volumes, or a failed completeness check MUST produce an error and no output files.

These properties are independent:

- Encryption provides confidentiality and authenticity.
- The key file provides possession.
- The password, when used, provides knowledge.
- PAR2 provides repair and a damage check.
- SHA-256 confirms the rebuilt sealed bytes.
- AES-GCM proves the opened payload.
- The ledger and manifest provide inventory and placement.

PAR2 MUST NOT be treated as proof of authenticity. A successful PAR2 repair MUST still be followed by SHA-256 verification and authenticated decryption. Authenticated decryption MUST NOT be treated as a repair method.

## 7. Quantum-safe statement

Version 1 protects stored objects with symmetric cryptography and SHA-256.

- Payload encryption and key wrap use AES-256-GCM.
- Identity and authenticity hashes use SHA-256.
- PAR2 CRC32 and MD5 are used only as PAR2 damage checks.

AES-256 is the version 1 quantum-safe cipher for stored files. Version 1 uses no RSA, Diffie-Hellman, ECDH, or ECDSA. Public-key post-quantum algorithms, including ML-KEM, are out of scope until a later version adds recipient key wrapping.

“Internal” custody means key files and passwords stay under the user's control. Open platforms MAY hold data volumes, recovery volumes, and manifests. They MUST NOT hold the key file.

## 8. Threat model

### 8.1 Attackers and faults in scope

- A party that obtains volumes, recovery data, and the manifest, but not the key file
- A party that obtains those public objects and the key file, when password mode is on, but not the password
- Accidental bit rot, truncation, missing slices, or a broken write-once plate
- Loss of any one failure domain under the default survival policy
- A storage host that can read every blob it stores

### 8.2 Required handling

- Data volumes, recovery volumes, and manifests MAY be stored on untrusted hosts
- Key files MUST be stored separately from public volumes
- In password mode, the password MUST be kept separately from the key file
- The ledger SHOULD be stored separately from public volumes and MUST NOT contain secrets
- Recovery volumes MUST be placed so that loss of one failure domain cannot destroy every copy of both data and recovery material needed for rebuild

### 8.3 Explicitly not claimed

Version 1 does not claim security if the attacker has the key file and, when required, the password. It does not claim security on a compromised endpoint. It does not claim that a forgotten password can be recovered. It does not claim rebuild after losses beyond the declared survival policy.

## 9. Algorithms

Version 1 uses a closed algorithm set. The user MUST NOT supply an arbitrary algorithm name.

| Use | Algorithm | Identifier |
| --- | --- | --- |
| Payload encryption | AES-256-GCM | `algorithm_id = 1` |
| Key wrap, password mode | AES-256-GCM | same identifier |
| Password KDF | Argon2id, version 1.3 | `kdf_id = 1` |
| Payload compression | zlib wrapper, RFC 1950 | header flag `compressed` |
| Recovery coding | PAR2, Parity Volume Set Specification 2.0 | `recovery_id = 1` |
| Sealed-object identity hash | SHA-256 | used by the manifest and ledger |
| PAR2 damage checks | CRC32 and MD5, as required by PAR2 | used only inside PAR2 |

Rules:

- An implementation MUST support every algorithm in this table.
- Open MUST reject any unknown `format_version`, `algorithm_id`, `kdf_id`, or `recovery_id`.
- Unauthenticated modes, including AES-ECB, AES-CBC without a MAC, and raw XOR, MUST NOT be offered.
- Later format versions MAY add algorithms. They MUST assign new identifiers and MUST keep version 1 readable.
- PAR2 encoding and decoding MUST follow the PAR2 specification. This document does not redefine PAR2 packet layouts.

AES-256-GCM parameters:

- Key length: 32 bytes
- Nonce length: 12 bytes
- Tag length: 16 bytes

Argon2id parameters for version 1:

- Salt length: 16 bytes
- Output length: 32 bytes
- Memory: 65536 KiB
- Iterations: 3
- Parallelism: 1

All keys, salts, nonces, and container identifiers MUST come from a cryptographically secure random number generator.

## 10. Secrets and uniqueness

Each seal operation MUST create:

- A new 16-byte `container_id`
- A new 32-byte data key
- A new 12-byte payload nonce
- A new key file bound to that `container_id`

Password mode MUST also create:

- A new 16-byte KDF salt
- A new 12-byte wrap nonce

Uniqueness rules:

- A data key MUST be used for exactly one sealed object.
- A payload nonce MUST be used with a given data key only once. Because each sealed object has a unique data key, a random 12-byte nonce is sufficient for version 1.
- The user MUST use a unique password for each password-mode sealed object. The software cannot enforce password uniqueness. The ledger MUST record that a password is required, and MAY record a hint. The hint MUST NOT be the password.
- A password MUST be encoded as UTF-8 bytes. The implementation MUST NOT trim, case-fold, or otherwise normalise the password before key derivation.
- Re-sealing the same source files MUST produce a new `container_id`, data key, nonce, key file, and survival set.
- An implementation MUST refuse to overwrite an existing key file unless the user explicitly requests replacement. Replacement MUST still generate new secrets.

## 11. Modes

Version 1 has exactly two modes.

### 11.1 Key-file mode

Open requires the rebuilt sealed object and the matching key file.

The key file stores the data key. Anyone who obtains that key file can open the sealed object. The user MUST protect the key file as a secret.

### 11.2 Password mode

Open requires the rebuilt sealed object, the matching key file, and the password.

The key file stores a wrapped data key. The password unwraps it. Possession of the key file alone MUST NOT open the sealed object. Knowledge of the password alone MUST NOT open the sealed object.

The mode is chosen at seal time and recorded in the sealed header, the key file, and the manifest. Open MUST reject objects whose modes or `container_id` values differ.

## 12. Payload

The payload is a binary archive of one or more files.

Archive layout, all integers unsigned and big-endian:

| Field | Size | Description |
| --- | --- | --- |
| `file_count` | 4 bytes | Number of files, at least 1 |
| Repeated `file_count` times: | | |
| `name_len` | 2 bytes | UTF-8 name length in bytes, 1 to 1024 |
| `name` | `name_len` | Relative UTF-8 path, `/` separators, no `.` or `..` segments |
| `file_size` | 8 bytes | Uncompressed file length |
| `file_bytes` | `file_size` | Raw file contents |

Rules:

- Names MUST be unique within one archive.
- Absolute paths, drive letters, and parent-directory segments MUST be rejected.
- Empty archives MUST be rejected.
- The archive MAY be compressed with the zlib wrapper defined in RFC 1950 before encryption. Compression is recorded in the header flag `compressed`.
- Compression MUST occur before encryption. Ciphertext MUST NOT be compressed.
- If `compressed` is set, open MUST decompress with the same zlib wrapper before parsing the archive.

## 13. Sealed object format

Assembled file extension: `.cds`

All integers are unsigned and big-endian. The header is authenticated as AES-GCM additional authenticated data. The header is not encrypted.

The sealed object is the cryptographic unit. Storage and rebuild operate on its data volumes. Open operates on the reassembled sealed object.

### 13.1 Header

| Offset | Field | Size | Value |
| --- | --- | --- | --- |
| 0 | `magic` | 4 | ASCII `CDS1` |
| 4 | `format_version` | 2 | `1` |
| 6 | `algorithm_id` | 2 | `1` |
| 8 | `flags` | 2 | See below |
| 10 | `container_id` | 16 | Random identifier |
| 26 | `nonce` | 12 | Payload nonce |
| 38 | `ciphertext_len` | 8 | Length of ciphertext, excluding tag |

Header length is 46 bytes.

`flags` bits:

| Bit | Name | Meaning when set |
| --- | --- | --- |
| 0 | `password_mode` | Password mode was used |
| 1 | `compressed` | Payload was zlib-compressed before encryption |
| 2-15 | reserved | MUST be zero on seal. Open MUST reject any non-zero reserved bit |

### 13.2 Body

| Field | Size |
| --- | --- |
| `ciphertext` | `ciphertext_len` |
| `tag` | 16 |

Seal of the cryptographic object:

1. Build the header with `ciphertext_len` equal to the payload length. AES-GCM ciphertext length equals plaintext length.
2. Encrypt the payload with the data key and `nonce`, using the 46-byte header as AAD.
3. Write header, ciphertext, and tag.

Open MUST authenticate the tag before releasing any plaintext. If authentication fails, the implementation MUST fail closed.

## 14. Key file format

File extension: `.cdskey`

All integers are unsigned and big-endian.

### 14.1 Common prefix

| Offset | Field | Size | Value |
| --- | --- | --- | --- |
| 0 | `magic` | 4 | ASCII `CDSK` |
| 4 | `format_version` | 2 | `1` |
| 6 | `algorithm_id` | 2 | `1` |
| 8 | `flags` | 2 | Bit 0 = `password_mode`. Other bits MUST be zero |
| 10 | `container_id` | 16 | MUST match the sealed object |

### 14.2 Key-file mode body

| Field | Size | Description |
| --- | --- | --- |
| `data_key` | 32 | Raw data key |

### 14.3 Password-mode body

| Field | Size | Description |
| --- | --- | --- |
| `kdf_id` | 2 | `1` |
| `salt` | 16 | Argon2id salt |
| `memory_kib` | 4 | `65536` |
| `iterations` | 4 | `3` |
| `parallelism` | 4 | `1` |
| `wrap_nonce` | 12 | AES-GCM nonce for the wrap |
| `wrapped_key` | 32 | Encrypted data key |
| `wrap_tag` | 16 | AES-GCM tag for the wrap |

Wrap AAD is the common prefix plus `kdf_id`, `salt`, `memory_kib`, `iterations`, `parallelism`, and `wrap_nonce`.

Open in password mode:

1. Derive the wrapping key with Argon2id from the password and stored KDF parameters.
2. Unwrap `wrapped_key` with AES-256-GCM.
3. If unwrap authentication fails, fail closed. Do not attempt payload decryption with a guessed key.

## 15. Survival set

The public drop format is the survival set. The assembled `.cds` file is the sealed object that the survival set protects and rebuilds.

### 15.1 Data volumes

After the sealed object is written, the splitter MUST cut it into `data_volume_count` data volumes.

Default: `data_volume_count = 4`.

Rules:

- `data_volume_count` MUST be at least 2.
- Volume `i` contains a contiguous byte range of the sealed object.
- Volumes MUST be consecutive, non-overlapping, and cover every sealed byte.
- The first `data_volume_count - 1` volumes SHOULD be as equal in length as possible.
- Data volume file names MUST be `{container_id_hex}.d{nnnn}`, where `container_id_hex` is the lowercase hex encoding of `container_id` and `nnnn` is the 1-based volume number, zero-padded to 4 digits.
- Each data volume is a PAR2 input file in the recovery set.

### 15.2 PAR2 recovery set

The recovery encoder MUST create a PAR2 recovery set over the data volumes.

Rules:

- `recovery_id = 1` means PAR2 as defined by the Parity Volume Set Specification 2.0.
- PAR2 slice size MUST be a multiple of 4.
- The PAR2 index file MUST be named `{container_id_hex}.par2`.
- PAR2 recovery volumes MUST use the PAR2 client naming form `{container_id_hex}.vol{start}+{count}.par2`.
- PAR2 MUST treat every data volume as a recovery-set input file.
- The manifest MAY be a PAR2 non-recovery input file. If it is included, damage to the manifest can be repaired. Manifest copies MUST still be stored as section 16 requires.
- Default redundancy MUST satisfy the survival policy in section 15.3.
- The user MAY request higher redundancy at seal time.

PAR2 already stores CRC32 and MD5 for slices and packets, and it keeps a repaired file only when the PAR2 file checks succeed. Those checks detect accidental damage. They are step 1 of the verification ladder in section 17.

### 15.3 Survival policy

Default survival policy: the survival set MUST rebuild the sealed object after the complete loss of any one failure domain, provided every remaining volume is intact.

To meet that default:

- Placement MUST assign volumes to failure domains so that loss of any one domain leaves enough intact data and recovery slices to rebuild.
- Recovery capacity MUST be large enough to replace every slice of the largest data volume.
- At least one PAR2 index copy and enough recovery slices MUST survive the loss of any one failure domain.
- The manifest MUST survive the loss of any one failure domain, by copies in at least two failure domains.

The user MAY declare a higher `survive_loss_count`. Seal MUST then create enough recovery data, and placement MUST use enough failure domains, to rebuild after that many complete domain losses.

Default PAR2 redundancy that only repairs a damaged file beside its source is insufficient for this policy. The recovery set MUST be sized for volume loss.

### 15.4 Placement

Placement writes each public volume to one or more locations and records those locations in the manifest and ledger.

Rules:

- A volume is an opaque blob with a file name, byte length, and SHA-256.
- Open platforms MAY store any public volume.
- The same volume MAY be stored in more than one failure domain.
- Key files MUST NOT be placed in the same public location as the survival set.
- Gather MUST be able to rebuild from the surviving locations, without requiring every original location to still exist.

## 16. Manifest

File extension: `.cdsman`

The manifest is a UTF-8 JSON object. It is not a secret. It MUST contain:

| Field | Meaning |
| --- | --- |
| `container_id` | Lowercase hex encoding of the 16-byte identifier |
| `format_version` | `1` |
| `algorithm_id` | `1` |
| `recovery_id` | `1` |
| `password_required` | Boolean |
| `compressed` | Boolean |
| `sealed_len` | Exact sealed-object length |
| `sealed_sha256` | Lowercase hex SHA-256 of the sealed object |
| `data_volume_count` | Number of data volumes |
| `survive_loss_count` | Declared number of failure domains that may be lost |
| `data_volumes` | Array of `{ "name", "offset", "length", "sha256" }` |
| `recovery_files` | Array of `{ "name", "length", "sha256" }` for the PAR2 index and recovery volumes |

The manifest MUST NOT contain the data key, the password, key-file contents, or payload contents.

Seal MUST write at least two copies of the manifest, intended for different failure domains. Gather MAY use any intact copy whose `container_id` matches.

## 17. Verification ladder

Rebuild and open MUST apply these checks in order:

1. **PAR2 damage check.** Use PAR2 CRC32 and MD5 to decide which slices and packets are intact. If any data volume is missing or damaged, repair it when enough intact slices remain. Accept a volume only when PAR2 verification succeeds.
2. **Sealed-object hash.** Reassemble the sealed object from the data volumes and require SHA-256 to equal `sealed_sha256`. Also require each data volume to match the SHA-256 recorded in the manifest.
3. **Authenticated decryption.** Require AES-256-GCM to accept the header, ciphertext, and tag under the data key.

All three steps MUST succeed. Step 1 proves the volumes match the PAR2 set under PAR2's damage checks. Step 2 proves the sealed bytes are the bytes that were sealed. Step 3 proves the opened payload is the payload that was sealed.

If any step fails, the implementation MUST fail closed.

## 18. Write-once and glass profile

Write-once media, including glass, use the same survival set as open platforms.

Rules:

- A sealed generation is written once. Volumes MUST NOT be updated in place.
- A later change MUST create a new `container_id` and a new survival set.
- A broken plate or unreadable region MUST be treated as missing or corrupt slices.
- Data volumes and the recovery material needed to replace them MUST be written to different plates or failure domains.
- Slice size and volume size SHOULD suit the medium. PAR2 slice size MUST remain a multiple of 4.
- After long storage or travel, open MUST gather, PAR2-repair, verify SHA-256, and only then decrypt.

Glass needs no separate cipher. It is a placement and durability profile over the same volumes.

## 19. Ledger

The ledger is a user-owned inventory. It is not a key store.

Recommended encoding: UTF-8 JSON. One ledger contains a `containers` array.

Each record MUST contain:

| Field | Meaning |
| --- | --- |
| `container_id` | Hex encoding of the 16-byte identifier |
| `created_at` | UTC timestamp |
| `format_version` | `1` |
| `algorithm_id` | `1` |
| `recovery_id` | `1` |
| `password_required` | Boolean |
| `sealed_sha256` | Hex SHA-256 of the sealed object |
| `survive_loss_count` | Declared survival policy |
| `manifest_locations` | One or more URIs or paths |
| `volume_locations` | Map of volume file name to one or more URIs or paths |
| `key_file_locations` | One or more URIs or paths |

Each record MAY contain:

| Field | Meaning |
| --- | --- |
| `password_hint` | Non-secret reminder. MUST NOT be the password |
| `notes` | User comment |

Each record MUST NOT contain:

- The data key
- The password
- Key-file contents
- Payload contents

The software MAY create or update ledger records. The user owns the ledger file. An automated ledger is allowed only as a file or store under the user's control.

The ledger SHOULD be backed up. The user SHOULD protect the ledger, because it reveals where volumes and key files are kept. Protection of the ledger MUST use a dedicated ledger secret that is not reused as a container data key or container password.

## 20. Seal procedure

A conforming seal MUST perform these steps in order:

1. Validate source paths and build the payload archive.
2. Compress the payload if requested.
3. Generate `container_id`, data key, and payload nonce.
4. If password mode is selected, read the password, generate salt and wrap nonce, and write a password-mode key file.
5. If key-file mode is selected, write a key-file-mode key file.
6. Write the sealed object.
7. Split the sealed object into data volumes.
8. Create the PAR2 recovery set over the data volumes, sized for the survival policy.
9. Write the manifest copies.
10. Optionally append a ledger record that contains locations and indicators only.

If any step fails, the implementation MUST NOT report success. Partial output SHOULD be deleted, except that an already written key file MUST NOT be deleted silently if the sealed object write succeeded. In that case the error MUST name the leftover files.

The assembled `.cds` file MAY be kept as a local working copy. The public stored form is the survival set.

## 21. Open procedure

A conforming open MUST perform these steps in order:

1. Locate a manifest copy, the key file, and the surviving volumes.
2. Gather every reachable data volume and PAR2 file named by the manifest.
3. Apply the verification ladder in section 17 through the sealed-object hash, repairing with PAR2 when needed.
4. Parse and validate the sealed header.
5. Parse and validate the key file. Reject mismatched `container_id`, mode, version, or algorithm.
6. If password mode is set, require the password and unwrap the data key.
7. Authenticate and decrypt the payload.
8. Decompress if `compressed` is set.
9. Parse the archive and write output files.

The implementation MUST NOT write output files until authentication has succeeded.

## 22. Error behaviour

The implementation MUST fail closed, with no plaintext output, when any of the following occurs:

- Missing key file
- No intact manifest copy
- Too few surviving volumes to satisfy PAR2 repair
- PAR2 repair or PAR2 verification fails
- Reassembled sealed object fails SHA-256
- Password required and missing, or password unwrap fails
- Unknown or unsupported format values
- Header, key file, and manifest disagree on `container_id`
- Sealed-object authentication fails
- Archive is malformed or contains illegal paths

Error messages MAY name the failed check. They MUST NOT include key material, passwords, or payload bytes.

## 23. Storage rules

- Public volumes and manifests MAY be stored in plain sight, including on third-party hosts and write-once media.
- Recovery volumes MUST be stored so the survival policy can be met after placement.
- A key file MUST NOT be stored inside a public volume.
- In key-file mode, a key file MUST NOT be stored in the same public location as the survival set.
- In password mode, a key file SHOULD still be stored separately from the survival set.
- Passwords MUST NOT be stored in the sealed object, key file, volumes, recovery set, manifest, or ledger.

## 24. Conformance

An implementation conforms to version 1 if it:

- Seals, gathers, rebuilds, and opens exactly as specified
- Writes key files, data volumes, PAR2 files, and manifests exactly as specified
- Implements every MUST and MUST NOT in this document
- Interoperates on the byte layouts in sections 12 to 14 and on PAR2 recovery sets

A ledger writer conforms if every record obeys section 19.

## 25. Resolved design decisions

1. Algorithm choice is a closed, versioned set. Version 1 uses AES-256-GCM, SHA-256, and PAR2.
2. AES-256-GCM is the quantum-safe cipher for stored objects. Public-key wrapping is deferred.
3. The user is responsible for secret custody. The software is responsible for safe cryptography, survival-set creation, and fail-closed checks.
4. PAR2 repairs volumes and checks accidental damage. SHA-256 confirms the sealed bytes. AES-GCM proves the opened payload.
5. The public drop format is the survival set of data volumes, PAR2 files, and manifests.
6. Default survival policy is rebuild after loss of any one failure domain.
7. The ledger stores locations and indicators. It does not store keys or passwords.
8. Each sealed object gets a new data key and a new key file. Passwords are unique per sealed object by user rule.
9. Password use is optional. When enabled, both the key file and the password are required.
10. Write-once glass uses the same volumes, with a write-once placement profile.
11. Unencrypted source files are outside the recovery path of this format.

## 26. References

- AES-GCM: NIST SP 800-38D
- AES: FIPS 197
- SHA-256: FIPS 180-4
- Argon2: RFC 9106
- zlib: RFC 1950
- NIST post-quantum FAQ: https://csrc.nist.gov/projects/post-quantum-cryptography/faqs
- Reed-Solomon coding: [J. Plank, CS-03-504](http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html)
- Reed-Solomon RAID: [J. Plank, SPE-9-97](http://web.eecs.utk.edu/~jplank/plank/papers/SPE-9-97.html)
- PAR recovery principles: [Parchive](https://en.wikipedia.org/wiki/Parchive)
- PAR2 specification: [Parity Volume Set Specification 2.0](https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html)
- PAR3 specification: [Parity Volume Set Specification v3.0](https://parchive.github.io/doc/Parity_Volume_Set_Specification_v3.0.html)
