# CryptoDataStore Specification

Status: draft  
Format version: 1  
This document is normative. `README.md` is an overview only. If the two differ, this specification wins.

The key words MUST, MUST NOT, SHOULD, SHOULD NOT, and MAY are to be interpreted as described in RFC 2119.

## 1. Purpose

CryptoDataStore seals files into an encrypted container that can be stored in plain sight. A matching key file, and optionally a password, are required to open it. Detached recovery data can restore missing or damaged container bytes after long-term storage. After any repair, authenticated decryption is the only proof that the opened files are the files that were sealed.

## 2. Scope

### 2.1 In scope

- Seal one or more files into a versioned container
- Open a container with the matching key file and, when required, the password
- Protect container bytes with detached forward error correction
- Support a user-owned ledger of locations and non-secret indicators
- Fail closed on any cryptographic, format, or recovery error

### 2.2 Out of scope for version 1

- Recovery of a lost key file or forgotten password
- Protection of a computer that is already compromised during seal or open
- Hiding the existence of a container
- Multi-user sharing and key escrow
- Secure erasure of original plaintext
- Forward error correction of unencrypted source files

Plaintext durability, if wanted, is a separate backup process. It is not part of the container format.

## 3. Terms

| Term | Meaning |
| --- | --- |
| Payload | The archive of source files, optionally compressed, before encryption |
| Container | The sealed object: header, ciphertext, and authentication tag |
| Key file | Secret file the user possesses. One key file belongs to one container |
| Password | Optional secret the user knows. Used only to wrap the data key |
| Data key | Random 256-bit key that encrypts one container |
| Ledger | User-owned inventory of containers, locations, and non-secret indicators |
| Recovery set | Detached Reed-Solomon data computed over sealed container bytes |
| Seal | Create payload, encrypt, write container, write key file, write recovery set |
| Open | Repair if needed, authenticate, decrypt, and extract files |
| Fail closed | Stop and emit no plaintext |

## 4. Responsibilities

The user is responsible for:

- Custody and backup of key files
- Custody of passwords
- Custody and backup of the ledger
- Choosing where containers, key files, and recovery sets are stored
- Using a unique password for each password-protected container

The software is responsible for:

- Generating unique container identifiers, data keys, salts, and nonces
- Using only the algorithms named in this specification
- Authenticating every container
- Refusing to open a container when authentication fails
- Writing no data key and no password into the ledger, container, or recovery set

User custody of secrets does not permit the software to offer unauthenticated encryption, reused nonces, or silent success after a failed check.

## 5. Security properties

A correct implementation MUST provide all of the following:

1. **Confidentiality.** Container bytes, recovery-set bytes, and ledger records MUST NOT reveal payload contents to a party that lacks the required secrets.
2. **Authenticity.** Open MUST succeed only if the container header, ciphertext, and tag authenticate under the data key.
3. **Possession.** Open MUST require the matching key file.
4. **Optional knowledge.** When password mode is used, open MUST also require the password.
5. **Durability.** Seal MUST create a recovery set. That recovery set MAY restore missing or damaged container bytes up to the configured recovery capacity.
6. **Fail-closed behaviour.** Wrong secrets, unknown format values, failed authentication, or insufficient recovery data MUST produce an error and no output files.

These properties are independent:

- Encryption provides confidentiality and authenticity.
- The key file provides possession.
- The password, when used, provides knowledge.
- Recovery data provides durability.
- The ledger provides inventory.

Recovery data MUST NOT be treated as proof of authenticity. A successful repair MUST still be followed by authenticated decryption. Authenticated decryption MUST NOT be treated as a repair method. A container with missing bytes MUST be repaired, or open MUST fail.

## 6. Threat model

### 6.1 Attackers and faults in scope

- A party that obtains the container and recovery set, but not the key file
- A party that obtains the container, recovery set, and key file, when password mode is on, but not the password
- Accidental bit rot, truncation, or missing slices during storage or transfer
- A storage host that can read every blob it stores

### 6.2 Required handling

- Containers and recovery sets MAY be stored on untrusted hosts
- Key files MUST be stored separately from containers
- In password mode, the password MUST be kept separately from the key file
- The ledger SHOULD be stored separately from containers and MUST NOT contain secrets

### 6.3 Explicitly not claimed

Version 1 does not claim security if the attacker has the key file and, when required, the password. It does not claim security on a compromised endpoint. It does not claim that a forgotten password can be recovered.

## 7. Algorithms

Version 1 uses a closed algorithm set. The user MUST NOT supply an arbitrary algorithm name.

| Use | Algorithm | Identifier |
| --- | --- | --- |
| Payload encryption | AES-256-GCM | `algorithm_id = 1` |
| Key wrap, password mode | AES-256-GCM | same identifier |
| Password KDF | Argon2id, version 1.3 | `kdf_id = 1` |
| Payload compression | zlib wrapper, RFC 1950 | header flag `compressed` |
| Recovery coding | Cauchy Reed-Solomon over GF(2^16) | `recovery_id = 1` |
| Slice, container, and identity hash | SHA-256 | used by the recovery set and ledger |

Rules:

- An implementation MUST support every algorithm in this table.
- Open MUST reject any unknown `format_version`, `algorithm_id`, `kdf_id`, or `recovery_id`.
- Unauthenticated modes, including AES-ECB, AES-CBC without a MAC, and raw XOR, MUST NOT be offered.
- Later format versions MAY add algorithms. They MUST assign new identifiers and MUST keep version 1 readable.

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

## 8. Secrets and uniqueness

Each seal operation MUST create:

- A new 16-byte `container_id`
- A new 32-byte data key
- A new 12-byte payload nonce
- A new key file bound to that `container_id`

Password mode MUST also create:

- A new 16-byte KDF salt
- A new 12-byte wrap nonce

Uniqueness rules:

- A data key MUST be used for exactly one container.
- A payload nonce MUST be used with a given data key only once. Because each container has a unique data key, a random 12-byte nonce is sufficient for version 1.
- The user MUST use a unique password for each password-mode container. The software cannot enforce password uniqueness. The ledger MUST record that a password is required, and MAY record a hint. The hint MUST NOT be the password.
- A password MUST be encoded as UTF-8 bytes. The implementation MUST NOT trim, case-fold, or otherwise normalise the password before key derivation.
- Re-sealing the same source files MUST produce a new `container_id`, data key, nonce, and key file.
- An implementation MUST refuse to overwrite an existing key file unless the user explicitly requests replacement. Replacement MUST still generate new secrets.

## 9. Modes

Version 1 has exactly two modes.

### 9.1 Key-file mode

Open requires the container and the matching key file.

The key file stores the data key. Anyone who obtains that key file can open the container. The user MUST protect the key file as a secret.

### 9.2 Password mode

Open requires the container, the matching key file, and the password.

The key file stores a wrapped data key. The password unwraps it. Possession of the key file alone MUST NOT open the container. Knowledge of the password alone MUST NOT open the container.

The mode is chosen at seal time and recorded in both the container header and the key file. Open MUST reject a container and key file whose modes or `container_id` values differ.

## 10. Payload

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

## 11. Container format

File extension: `.cds`

All integers are unsigned and big-endian. The header is authenticated as AES-GCM additional authenticated data. The header is not encrypted.

### 11.1 Header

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

### 11.2 Body

| Field | Size |
| --- | --- |
| `ciphertext` | `ciphertext_len` |
| `tag` | 16 |

Seal:

1. Build the header with `ciphertext_len` equal to the payload length. AES-GCM ciphertext length equals plaintext length.
2. Encrypt the payload with the data key and `nonce`, using the 46-byte header as AAD.
3. Write header, ciphertext, and tag.

Open MUST authenticate the tag before releasing any plaintext. If authentication fails, the implementation MUST fail closed.

## 12. Key file format

File extension: `.cdskey`

All integers are unsigned and big-endian.

### 12.1 Common prefix

| Offset | Field | Size | Value |
| --- | --- | --- | --- |
| 0 | `magic` | 4 | ASCII `CDSK` |
| 4 | `format_version` | 2 | `1` |
| 6 | `algorithm_id` | 2 | `1` |
| 8 | `flags` | 2 | Bit 0 = `password_mode`. Other bits MUST be zero |
| 10 | `container_id` | 16 | MUST match the container |

### 12.2 Key-file mode body

| Field | Size | Description |
| --- | --- | --- |
| `data_key` | 32 | Raw data key |

### 12.3 Password-mode body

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

## 13. Recovery set

File extension: `.cdsrec`

The recovery set is detached. It is computed over the exact sealed container bytes, from the first header byte through the last tag byte.

### 13.1 Purpose

The recovery set restores container bytes. It does not decrypt, authenticate, or identify the user.

### 13.2 Coding

- Split the container into `data_slice_count` slices of `slice_size` bytes.
- The last data slice MUST be padded with zeros to `slice_size`. The padding is not part of the container. After repair, the container MUST be truncated to `container_len`.
- Produce `recovery_slice_count` recovery slices with the Cauchy Reed-Solomon construction in section 13.2.1.
- Any `data_slice_count` intact slices from the combined set of data and recovery slices MUST be sufficient to reconstruct the container.

Version 1 defaults:

- `slice_size` = 65536 when `container_len` is at least 65536. When `container_len` is smaller than 65536, `slice_size` = `container_len`, or `container_len + 1` if `container_len` is odd.
- `recovery_slice_count` = max(1, ceil(`data_slice_count` / 10))

The user MAY request a higher recovery count at seal time. The chosen values MUST be stored in the recovery set.

Slice rules:

- `slice_size` MUST be even and at least 2.
- `data_slice_count` MUST equal `ceil(container_len / slice_size)`.
- `data_slice_count + recovery_slice_count` MUST be at most 65535.
- If the default `slice_size` would break the previous rule, seal MUST increase `slice_size` to the smallest even value that keeps the total slice count within 65535.
- Default recovery capacity repairs partial damage. It does not rebuild a container that is entirely missing. A user who needs reconstruction from the recovery set alone MUST set `recovery_slice_count` to at least `data_slice_count`.

### 13.2.1 Cauchy Reed-Solomon parameters

`recovery_id = 1` MUST use this construction and no other:

- Field: GF(2^16)
- Primitive polynomial: `x^16 + x^12 + x^3 + x + 1` (`0x1100B`)
- Symbols: each pair of slice bytes is one big-endian 16-bit field element
- Let `k = data_slice_count` and `m = recovery_slice_count`
- Data evaluation points: `X[j] = j` for `j` from `0` to `k - 1`
- Recovery evaluation points: `Y[i] = k + i` for `i` from `0` to `m - 1`
- Cauchy matrix entry: `C[i, j] = 1 / (X[j] XOR Y[i])` in GF(2^16)
- Recovery slice `i` is the symbol-wise sum, for `j` from `0` to `k - 1`, of `C[i, j]` multiplied by data slice `j`

Data slices remain the original container slices. Recovery slices are stored in the recovery set. Decoding MUST treat every slice that is absent or hash-mismatched as an erasure.

### 13.3 Recovery set layout

| Field | Size | Description |
| --- | --- | --- |
| `magic` | 4 | ASCII `CDSR` |
| `format_version` | 2 | `1` |
| `recovery_id` | 2 | `1` |
| `container_id` | 16 | MUST match the container |
| `container_len` | 8 | Exact sealed container length |
| `container_sha256` | 32 | SHA-256 of the exact sealed container |
| `slice_size` | 4 | Slice length in bytes |
| `data_slice_count` | 4 | Number of data slices |
| `recovery_slice_count` | 4 | Number of recovery slices |
| Repeated `data_slice_count` times: | | |
| `slice_index` | 4 | Data slice index, starting at `0` |
| `slice_sha256` | 32 | SHA-256 of that padded data slice |
| Repeated `recovery_slice_count` times: | | |
| `slice_index` | 4 | Recovery slice index, starting at `data_slice_count` |
| `slice_sha256` | 32 | SHA-256 of that recovery slice |
| `slice_bytes` | `slice_size` | Recovery slice |

The recovery set stores hashes of data slices and the full recovery slices. Data slice bytes stay in the container and are read in order. Data-slice hashes MUST be computed over the padded slice, including the zero padding of the last slice.

### 13.4 Repair rules

1. If the container length and SHA-256 already match the recovery set, repair MUST NOT rewrite the container.
2. If the container is missing, truncated, or hash-mismatched, the implementation MUST attempt reconstruction when a recovery set is present.
3. A data slice is intact only when it is present and matches its recorded `slice_sha256`. A recovery slice is intact only when it is present and matches its recorded `slice_sha256`.
4. Any slice that is absent or hash-mismatched MUST be treated as an erasure.
5. If at least `data_slice_count` intact slices remain, reconstruct the padded container, truncate it to `container_len`, and compute SHA-256.
6. After reconstruction, SHA-256 of the rebuilt container MUST equal `container_sha256`. If it does not, fail closed.
7. After a matching repair, open MUST still perform authenticated decryption.
8. If fewer than `data_slice_count` intact slices remain, fail closed.
9. Recovery-set `container_id` MUST match the container header when a header can be read. If the header is missing, repair MAY proceed from the recovery set alone, and the later header parse MUST still match `container_id`.
10. If no recovery set is present and the container is damaged, open MUST fail closed.

A recovery set MAY be stored beside the container, on another medium, or in more than one place. The ledger records those locations. The recovery set is not a secret, because it is derived from ciphertext. It MUST still be kept available, because durability depends on it.

## 14. Ledger

The ledger is a user-owned inventory. It is not a key store.

Recommended encoding: UTF-8 JSON. One ledger contains a `containers` array.

Each record MUST contain:

| Field | Meaning |
| --- | --- |
| `container_id` | Hex encoding of the 16-byte identifier |
| `created_at` | UTC timestamp |
| `format_version` | `1` |
| `algorithm_id` | `1` |
| `password_required` | Boolean |
| `container_sha256` | Hex SHA-256 of the sealed container |
| `container_locations` | One or more URIs or paths |
| `key_file_locations` | One or more URIs or paths |
| `recovery_locations` | One or more URIs or paths |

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

The ledger SHOULD be backed up. The user SHOULD protect the ledger, because it reveals where containers and key files are kept. Protection of the ledger MUST use a dedicated ledger secret that is not reused as a container data key or container password.

## 15. Seal procedure

A conforming seal MUST perform these steps in order:

1. Validate source paths and build the payload archive.
2. Compress the payload if requested.
3. Generate `container_id`, data key, and payload nonce.
4. If password mode is selected, read the password, generate salt and wrap nonce, and write a password-mode key file.
5. If key-file mode is selected, write a key-file-mode key file.
6. Write the sealed container.
7. Compute SHA-256 of the sealed container and write the recovery set.
8. Optionally append a ledger record that contains locations and indicators only.

If any step fails, the implementation MUST NOT report success. Partial output SHOULD be deleted, except that an already written key file MUST NOT be deleted silently if the container write succeeded. In that case the error MUST name the leftover files.

## 16. Open procedure

A conforming open MUST perform these steps in order:

1. Locate the container and key file. Locate the recovery set when one is available.
2. If a recovery set is present, apply the repair rules in section 13.4.
3. If no recovery set is present, continue only with the container bytes as found. Damage that prevents a later successful authentication MUST fail closed.
4. Parse and validate the container header.
5. Parse and validate the key file. Reject mismatched `container_id`, mode, version, or algorithm.
6. If password mode is set, require the password and unwrap the data key.
7. Authenticate and decrypt the payload.
8. Decompress if `compressed` is set.
9. Parse the archive and write output files.

The implementation MUST NOT write output files until authentication has succeeded.

Successful completion of step 7 is the proof that the payload is the payload that was sealed under that data key. A matching `container_sha256` is only proof that the container bytes match the bytes that were sealed. Both checks have distinct roles, and open requires authentication even when the hash already matches.

## 17. Error behaviour

The implementation MUST fail closed, with no plaintext output, when any of the following occurs:

- Missing container or key file
- A recovery set is present and repair fails
- Password required and missing, or password unwrap fails
- Unknown or unsupported format values
- Header, key file, and recovery set disagree on `container_id`
- Container authentication fails
- Recovery cannot rebuild a container whose SHA-256 matches the recovery set
- A damaged container is presented without a recovery set
- Archive is malformed or contains illegal paths

Error messages MAY name the failed check. They MUST NOT include key material, passwords, or payload bytes.

## 18. Storage rules

- A container MAY be stored in plain sight, including on a third-party host.
- A recovery set MAY be stored with the container or apart from it. Keeping at least one copy apart from the container improves durability.
- A key file MUST NOT be stored inside its container.
- In key-file mode, a key file MUST NOT be stored in the same public location as its container.
- In password mode, a key file SHOULD still be stored separately from its container.
- Passwords MUST NOT be stored in the container, key file, recovery set, or ledger.

## 19. Conformance

An implementation conforms to version 1 if it:

- Seals and opens containers exactly as specified
- Writes key files and recovery sets exactly as specified
- Implements every MUST and MUST NOT in this document
- Interoperates on the byte layouts in sections 10 to 13

A ledger writer conforms if every record obeys section 14.

## 20. Resolved design decisions

These decisions remove contradictions in the earlier project notes.

1. Algorithm choice is a closed, versioned set. Version 1 uses AES-256-GCM only.
2. The user is responsible for secret custody. The software is responsible for safe cryptography and fail-closed checks.
3. Forward error correction repairs bytes. AES-GCM authentication proves the opened payload.
4. Recovery data is computed over the sealed container, stored in a detached recovery set, and located by the ledger.
5. The ledger stores locations and indicators. It does not store keys or passwords.
6. Each container gets a new data key and a new key file. Passwords are unique per container by user rule.
7. Password use is optional. When enabled, both the key file and the password are required.
8. Unencrypted source files are outside the recovery path of this format.

## 21. References

- AES-GCM: NIST SP 800-38D
- Argon2: RFC 9106
- Reed-Solomon coding: [J. Plank, CS-03-504](http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html)
- PAR recovery principles: [Parchive](https://en.wikipedia.org/wiki/Parchive)
- PAR2 specification: [Parity Volume Set Specification](https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html)
