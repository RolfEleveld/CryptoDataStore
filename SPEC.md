# CryptoDataStore Specification

Status: draft  
Format version: 1  
This document is normative. `README.md` is an overview only. If the two differ, this specification wins.

The key words MUST, MUST NOT, SHOULD, SHOULD NOT, and MAY are to be interpreted as described in RFC 2119.

## 1. Purpose

CryptoDataStore turns files into a quantum-safe sealed object, protects that object with PAR2 recovery data, and lets the pieces live on open platforms or write-once media so the original can be reconstituted from any sufficient surviving set.

Open requires a threshold of matching key shares, and optionally a password and a frozen public document. A key share MAY be carried as a QR code with built-in recovery. After any repair, authenticated decryption is the proof that the opened files are the files that were sealed.

## 2. Scope

### 2.1 In scope

- Pack one or more files into a versioned payload
- Seal the payload with AES-256-GCM
- Split the data key into Shamir shares and encode shares as key files or QR codes
- Bind open to an optional frozen public document
- Conceal an optional extra copy of a share by steganography
- Protect the sealed bytes with a PAR2 recovery set
- Split the sealed object and recovery output into droppable volumes
- Place volumes on open platforms or write-once media
- Gather surviving volumes, rebuild the sealed object, and open it
- Record locations and non-secret indicators in a user-owned ledger
- Fail closed on any cryptographic, format, recovery, share, or gather error

### 2.2 Out of scope for version 1

- Recovery of a lost threshold of key shares or a forgotten password
- Protection of a computer that is already compromised during seal or open
- Hiding the existence of stored volumes
- Multi-user sharing and key escrow
- Public-key encryption and recipient key wrapping
- Secure erasure of original plaintext
- PAR2 protection of unencrypted source files
- Treating a changing public web page as a durable key share

Plaintext durability, if wanted, is a separate backup process. It is not part of this format.

## 3. Terms

| Term | Meaning |
| --- | --- |
| Payload | The archive of source files, optionally compressed, before encryption |
| Sealed object | Header, ciphertext, and authentication tag. File form: `.cds` |
| Data key | Random 256-bit key that encrypts one sealed object |
| Key material | The bytes that open needs in order to obtain the data key: the raw data key, or the password-wrapped data key |
| Key share | One Shamir share of the key material, or the unsplit key material in 1-of-1 mode |
| Key file | Durable file form of one key share. Extension: `.cdskey` |
| QR share | QR encoding of one key share, with QR error correction |
| Share set | All shares created for one sealed object, plus the declared threshold |
| Password | Optional secret the user knows. Used only to wrap the data key |
| Public document | Optional frozen document whose exact bytes are required at open |
| Concealed share | Optional steganographic copy of one key share |
| Data volume | One droppable piece of the sealed object |
| Recovery set | PAR2 index and recovery volumes computed over the data volumes |
| Survival set | The data volumes, recovery set, and manifest for one sealed object |
| Manifest | Non-secret inventory of one survival set |
| Ledger | User-owned inventory of survival sets, locations, and non-secret indicators |
| Failure domain | One platform, host, plate, or other place that can fail independently |
| Seal | Pack, encrypt, create shares, split, create PAR2 data, write the manifest |
| Gather | Collect surviving volumes and shares from recorded locations |
| Rebuild | PAR2-repair missing or damaged volumes and reassemble the sealed object |
| Open | Rebuild if needed, recover key material, authenticate, decrypt, and extract files |
| Fail closed | Stop and emit no plaintext |

## 4. Components

A conforming system is built from these components. Each component MUST perform only the job named here.

| Component | Job |
| --- | --- |
| Packer | Turn source files into one archive payload |
| Sealer | Encrypt and authenticate the payload |
| Key splitter | Split key material into Shamir shares |
| Share encoder | Write durable key files and QR shares |
| Document binder | Bind open to a frozen public document when requested |
| Share concealer | Write an optional steganographic copy of a share |
| Key gatherer | Collect threshold shares and recover key material |
| Splitter | Cut the sealed object into data volumes |
| Recovery encoder | Build a PAR2 set over the data volumes |
| Placement | Record where each volume, share, manifest, and ledger copy lives |
| Gatherer | Collect surviving volumes from any listed place |
| Rebuilder | PAR2-repair, reassemble the sealed object, and verify SHA-256 |
| Opener | Authenticate, decrypt, and unpack |
| Ledger | Store identifiers, locations, hashes, and non-secret indicators |

Open platforms and glass media store opaque volumes. They MUST NOT be required to understand the payload, the key shares, the password, or the public document.

## 5. Responsibilities

The user is responsible for:

- Custody and backup of key shares
- Custody of passwords
- Custody of any frozen public document required at open
- Custody and backup of the ledger
- Choosing failure domains for volumes, shares, documents, and manifests
- Using a unique password for each password-protected sealed object
- Keeping fewer than the threshold number of secret shares in any one failure domain

The software is responsible for:

- Generating unique container identifiers, data keys, salts, and nonces
- Using only the algorithms named in this specification
- Creating a survival set that meets the declared survival policy
- Creating a share set that meets the declared threshold
- Authenticating every sealed object
- Refusing to open a sealed object when authentication fails
- Writing no data key, no share secret, and no password into the ledger, manifest, volumes, or recovery set

User custody of secrets does not permit the software to offer unauthenticated encryption, reused nonces, or silent success after a failed check.

## 6. Security and durability properties

A correct implementation MUST provide all of the following:

1. **Confidentiality.** Volume bytes, recovery bytes, manifest records, and ledger records MUST NOT reveal payload contents to a party that lacks the required secrets.
2. **Authenticity.** Open MUST succeed only if the sealed header, ciphertext, and tag authenticate under the data key.
3. **Possession.** Open MUST require the declared threshold of matching secret key shares.
4. **Optional knowledge.** When password mode is used, open MUST also require the password.
5. **Optional document binding.** When document binding is used, open MUST also require the frozen public document bytes.
6. **Durability.** Seal MUST create a survival set that can rebuild the sealed object after the declared volume losses. QR shares MUST use error correction so a partly damaged symbol can still decode.
7. **Completeness.** After rebuild, PAR2 checks, SHA-256, and AES-GCM MUST all succeed before any file is written.
8. **Fail-closed behaviour.** Wrong secrets, unknown format values, failed authentication, insufficient shares, insufficient surviving volumes, or a failed completeness check MUST produce an error and no output files.

These properties are independent:

- Encryption provides confidentiality and authenticity.
- Secret key shares provide possession.
- The password, when used, provides knowledge.
- A frozen public document, when used, provides binding.
- QR error correction repairs one damaged printed share.
- Shamir sharing recovers key material after share loss below the spare-share limit.
- Steganography conceals a share copy. It does not replace a durable share.
- PAR2 provides repair and a damage check for sealed volumes.
- SHA-256 confirms the rebuilt sealed bytes.
- AES-GCM proves the opened payload.
- The ledger and manifest provide inventory and placement.

PAR2 MUST NOT be treated as proof of authenticity. A successful PAR2 repair MUST still be followed by SHA-256 verification and authenticated decryption. Authenticated decryption MUST NOT be treated as a repair method. QR error correction MUST NOT be treated as a substitute for Shamir share recovery. Steganography MUST NOT be treated as a substitute for a durable key share.

## 7. Quantum-safe statement

Version 1 protects stored objects with symmetric cryptography and SHA-256.

- Payload encryption and key wrap use AES-256-GCM.
- Identity and authenticity hashes use SHA-256.
- Document binding uses SHA-256 and HKDF-SHA256.
- PAR2 CRC32 and MD5 are used only as PAR2 damage checks.
- QR CRC and Reed-Solomon checks are used only as QR damage checks.

AES-256 is the version 1 quantum-safe cipher for stored files. Version 1 uses no RSA, Diffie-Hellman, ECDH, or ECDSA. Public-key post-quantum algorithms, including ML-KEM, are out of scope until a later version adds recipient key wrapping.

“Internal” custody means secret key shares and passwords stay under the user's control. Open platforms MAY hold data volumes, recovery volumes, and manifests. They MUST NOT hold a secret key share.

## 8. Threat model

### 8.1 Attackers and faults in scope

- A party that obtains volumes, recovery data, and the manifest, but fewer than the threshold of secret shares
- A party that obtains those public objects and the threshold of shares, when password mode is on, but not the password
- A party that obtains the threshold of shares and, when required, the password, but not a required frozen public document
- Accidental bit rot, truncation, missing slices, a torn QR print, or a broken write-once plate
- Loss of any one failure domain under the default survival policy
- Loss of fewer shares than the spare-share count
- A storage host that can read every blob it stores

### 8.2 Required handling

- Data volumes, recovery volumes, and manifests MAY be stored on untrusted hosts
- Secret key shares MUST be stored separately from public volumes
- In password mode, the password MUST be kept separately from the key shares
- The ledger SHOULD be stored separately from public volumes and MUST NOT contain secrets
- Recovery volumes MUST be placed so that loss of one failure domain cannot destroy every copy of both data and recovery material needed for rebuild
- A public document MAY be stored in plain sight. Its SHA-256 MUST be recorded. Its bytes MUST remain frozen

### 8.3 Explicitly not claimed

Version 1 does not claim security if the attacker has the threshold of secret shares and, when required, the password and frozen document. It does not claim security on a compromised endpoint. It does not claim that a forgotten password can be recovered. It does not claim rebuild after losses beyond the declared survival policy. It does not claim that a public document adds secrecy. It does not claim that steganography survives format conversion, recompression, or media migration.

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
| Key sharing | Shamir over GF(2^8) | `share_scheme_id = 1` |
| QR share carrier | QR Code, ISO/IEC 18004, ECC level H | `share_carrier_id = 1` |
| Document binding | SHA-256 and HKDF-SHA256, RFC 5869 | `document_bind_id = 1` |
| Share concealment | PNG LSB, `conceal_id = 1` | optional extra copy only |

Rules:

- An implementation MUST support every algorithm in this table except share concealment, which MUST be supported when the implementation offers concealment.
- Open MUST reject any unknown `format_version`, `algorithm_id`, `kdf_id`, `recovery_id`, `share_scheme_id`, `share_carrier_id`, `document_bind_id`, or `conceal_id`.
- Unauthenticated modes, including AES-ECB, AES-CBC without a MAC, and raw XOR, MUST NOT be offered.
- Later format versions MAY add algorithms. They MUST assign new identifiers and MUST keep version 1 readable.
- PAR2 encoding and decoding MUST follow the PAR2 specification. This document does not redefine PAR2 packet layouts.
- QR encoding and decoding MUST follow ISO/IEC 18004.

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

Shamir parameters for version 1:

- Field: GF(2^8)
- Primitive polynomial: `x^8 + x^4 + x^3 + x + 1` (`0x11B`)
- Each key-material byte is shared independently
- Share index `x` is the share number, 1 to 255
- The secret is the polynomial value at `x = 0`

HKDF-SHA256 parameters for document binding:

- Salt: `container_id`
- Info: ASCII `CDS1-doc-bind`
- Output length: equal to the key-material length

All keys, salts, nonces, Shamir coefficients, and container identifiers MUST come from a cryptographically secure random number generator.

## 10. Secrets and uniqueness

Each seal operation MUST create:

- A new 16-byte `container_id`
- A new 32-byte data key
- A new 12-byte payload nonce
- A new share set bound to that `container_id`

Password mode MUST also create:

- A new 16-byte KDF salt
- A new 12-byte wrap nonce

Uniqueness rules:

- A data key MUST be used for exactly one sealed object.
- A payload nonce MUST be used with a given data key only once. Because each sealed object has a unique data key, a random 12-byte nonce is sufficient for version 1.
- The user MUST use a unique password for each password-mode sealed object. The software cannot enforce password uniqueness. The ledger MUST record that a password is required, and MAY record a hint. The hint MUST NOT be the password.
- A password MUST be encoded as UTF-8 bytes. The implementation MUST NOT trim, case-fold, or otherwise normalise the password before key derivation.
- Re-sealing the same source files MUST produce a new `container_id`, data key, nonce, share set, and survival set.
- An implementation MUST refuse to overwrite an existing key file unless the user explicitly requests replacement. Replacement MUST still generate new secrets.

## 11. Modes

Version 1 has two custody modes and two wrapping modes. They combine independently.

### 11.1 Share custody

Default share policy: `share_threshold = 2`, `share_count = 3`.

Family lockbox profile: `share_threshold = 3`, `share_count = 4`. One share is issued to each of four family members. Any three remaining members MUST be able to recover the lockbox key material. The lockbox payload is the set of other keys.

Rules:

- `share_count` MUST be at least 1 and at most 255.
- `share_threshold` MUST be at least 1 and at most `share_count`.
- When `share_count = 1`, `share_threshold` MUST be 1, and the single share MUST contain the key material itself.
- When `share_count > 1`, the key splitter MUST Shamir-split the key material. Any `share_threshold` distinct shares MUST recover the key material. Any smaller set MUST reveal nothing about the key material.
- Open MUST require `share_threshold` matching secret shares.
- A public document MUST NOT count as a secret share.

### 11.2 Key-file wrapping

When password mode is off, key material is the raw data key. Anyone who recovers that key material can open the sealed object. The user MUST protect the threshold of shares as secrets.

### 11.3 Password wrapping

When password mode is on, key material is the password-wrapped data key. Open requires the threshold of shares and the password. Possession of the shares alone MUST NOT open the sealed object. Knowledge of the password alone MUST NOT open the sealed object.

The wrapping mode is chosen at seal time and recorded in the sealed header, each key share, and the manifest. Open MUST reject objects whose modes or `container_id` values differ.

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
| 2 | `document_bound` | A frozen public document is required at open |
| 3-15 | reserved | MUST be zero on seal. Open MUST reject any non-zero reserved bit |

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

## 14. Key material, shares, and carriers

### 14.1 Key material

Key material is the byte string that the share set protects.

Key-file wrapping, no document binding:

- 32-byte raw data key

Password wrapping, no document binding:

- The password-mode body in section 14.4

When `document_bound` is set, the key material above MUST first be XOR-masked with HKDF-SHA256 output of the same length, derived from the frozen document hash as section 14.6 specifies. The share set then protects the masked key material.

### 14.2 Key share file

File extension: `.cdskey`

All integers are unsigned and big-endian.

| Offset | Field | Size | Value |
| --- | --- | --- | --- |
| 0 | `magic` | 4 | ASCII `CDSK` |
| 4 | `format_version` | 2 | `1` |
| 6 | `algorithm_id` | 2 | `1` |
| 8 | `flags` | 2 | Bit 0 = `password_mode`. Bit 1 = `document_bound`. Other bits MUST be zero |
| 10 | `container_id` | 16 | MUST match the sealed object |
| 26 | `share_scheme_id` | 2 | `1` |
| 28 | `share_threshold` | 1 | Declared threshold |
| 29 | `share_count` | 1 | Declared share count |
| 30 | `share_index` | 1 | Share number, 1 to `share_count` |
| 31 | `payload_len` | 2 | Length of `share_payload` |
| 33 | `share_payload` | `payload_len` | Unsplit key material, or one Shamir share |
| 33+`payload_len` | `share_sha256` | 32 | SHA-256 of every preceding byte in the file |

Rules:

- `payload_len` MUST equal the key-material length.
- In 1-of-1 mode, `share_payload` MUST be the key material.
- In Shamir mode, `share_payload` MUST be the Shamir share for `share_index`.
- Open MUST reject a share whose `share_sha256` does not match.
- Open MUST reject shares that disagree on `container_id`, flags, threshold, count, version, or algorithm.
- Key share file names MUST be `{container_id_hex}.s{nnn}.cdskey`, where `nnn` is the 1-based share index, zero-padded to 3 digits.

### 14.3 QR share

File extension: `.png`

A QR share MUST encode the exact bytes of one key share file.

Rules:

- `share_carrier_id = 1` means a QR Code with error correction level H.
- The QR payload MUST be the binary key-share file, not a textual transcription.
- QR file names MUST be `{container_id_hex}.s{nnn}.png`.
- Decode MUST use the QR error correction before the share checksum is tested.
- A torn or stained print MAY still decode. If QR decoding fails, that share is missing.
- A successfully decoded QR share MUST still pass the key-share checksum and the later key-material checks.
- Seal SHOULD write both a `.cdskey` share and a QR share for each secret share. The durable `.cdskey` file remains the archival share. The QR share is the printable carrier.

QR level H recovers about 30 percent of codewords. That recovery applies to one symbol. Loss of an entire share is handled by Shamir spare shares.

### 14.4 Password-mode body

When password mode is on, the unmasked key material is:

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

Wrap AAD is ASCII `CDSW` plus `container_id`, `kdf_id`, `salt`, `memory_kib`, `iterations`, `parallelism`, and `wrap_nonce`.

### 14.5 Recovering the data key

1. Collect at least `share_threshold` intact shares with the same `container_id`.
2. Recover the masked or unmasked key material by Shamir combine, or by reading the single share in 1-of-1 mode.
3. If `document_bound` is set, unmask the key material as section 14.6 specifies.
4. If password mode is off, the result is the data key.
5. If password mode is on, derive the wrapping key with Argon2id from the password and stored KDF parameters, then unwrap `wrapped_key` with AES-256-GCM.
6. If unwrap authentication fails, fail closed. Do not attempt payload decryption with a guessed key.

### 14.6 Public document binding

A public document MAY be required at open.

Rules:

- `document_bind_id = 1` means the document is identified by SHA-256 of its exact bytes.
- The document bytes MUST be frozen. A later edition, reprint, or changed file is a different document.
- Seal MUST record `document_sha256` in the manifest and ledger.
- Seal MUST compute `document_hash = SHA-256(document_bytes)` and `mask = HKDF-SHA256(ikm = document_hash, salt = container_id, info = "CDS1-doc-bind")`.
- The mask length MUST equal the unmasked key-material length.
- Masked key material MUST be `unmasked_key_material XOR mask`.
- Open MUST recompute the hash from the presented document and fail closed if it does not equal `document_sha256`.
- A public document adds binding and availability of a required input. It MUST NOT be counted as a secret share.
- The ledger MAY name the document. The ledger MUST NOT store secret shares.

### 14.7 Steganographic concealment

Steganography MAY hide an extra copy of one key share.

Rules:

- `conceal_id = 1` means a PNG carrier using least-significant-bit embedding in the red, green, and blue channels, in row-major order.
- The embedded blob MUST be: ASCII `CDSC`, 4-byte big-endian share length, the key-share file bytes, and SHA-256 of those share bytes.
- Concealment MUST write a new PNG. It MUST NOT modify a public survival-set volume.
- Seal MUST still write the durable `.cdskey` share. A concealed copy MUST NOT be the only copy of a share.
- Extraction MUST verify the embedded SHA-256 before the share is accepted.
- Concealment is optional. Failure to extract a concealed copy MUST fall back to the durable share. If no durable share remains, that share is missing.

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
- PAR2 recovery volumes MUST use the PAR2 naming form `{container_id_hex}.vol{start}-{end}.par2`, with zero-padded exponent ranges as required by the PAR2 specification.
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
- Secret key shares MUST NOT be placed in the same public location as the survival set.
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
| `share_scheme_id` | `1` |
| `password_required` | Boolean |
| `compressed` | Boolean |
| `document_bound` | Boolean |
| `share_threshold` | Declared share threshold |
| `share_count` | Declared share count |
| `sealed_len` | Exact sealed-object length |
| `sealed_sha256` | Lowercase hex SHA-256 of the sealed object |
| `data_volume_count` | Number of data volumes |
| `survive_loss_count` | Declared number of failure domains that may be lost |
| `data_volumes` | Array of `{ "name", "offset", "length", "sha256" }` |
| `recovery_files` | Array of `{ "name", "length", "sha256" }` for the PAR2 index and recovery volumes |

When `document_bound` is true, the manifest MUST also contain `document_sha256`.

The manifest MUST NOT contain the data key, any share payload, the password, key-file contents, or payload contents.

Seal MUST write at least two copies of the manifest, intended for different failure domains. Gather MAY use any intact copy whose `container_id` matches.

## 17. Verification ladder

Rebuild and open MUST apply these checks in order:

1. **PAR2 damage check.** Use PAR2 CRC32 and MD5 to decide which slices and packets are intact. If any data volume is missing or damaged, repair it when enough intact slices remain. Accept a volume only when PAR2 verification succeeds.
2. **Sealed-object hash.** Reassemble the sealed object from the data volumes and require SHA-256 to equal `sealed_sha256`. Also require each data volume to match the SHA-256 recorded in the manifest.
3. **Authenticated decryption.** Require AES-256-GCM to accept the header, ciphertext, and tag under the data key.

All three steps MUST succeed. Step 1 proves the volumes match the PAR2 set under PAR2's damage checks. Step 2 proves the sealed bytes are the bytes that were sealed. Step 3 proves the opened payload is the payload that was sealed.

If any step fails, the implementation MUST fail closed.

Share recovery has its own checks, applied before step 3:

1. QR decode, when a QR share is used
2. Key-share checksum
3. Shamir combine of the threshold shares
4. Document unmask, when `document_bound` is set
5. Password unwrap, when password mode is set

## 18. Write-once and glass profile

Write-once media, including glass, use the same survival set as open platforms.

Rules:

- A sealed generation is written once. Volumes MUST NOT be updated in place.
- A later change MUST create a new `container_id` and a new survival set.
- A broken plate or unreadable region MUST be treated as missing or corrupt slices.
- Data volumes and the recovery material needed to replace them MUST be written to different plates or failure domains.
- Slice size and volume size SHOULD suit the medium. PAR2 slice size MUST remain a multiple of 4.
- After long storage or travel, open MUST gather, PAR2-repair, verify SHA-256, and only then decrypt.
- A QR share MAY be printed or etched. QR level H is the recovery method for partial symbol damage.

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
| `share_scheme_id` | `1` |
| `password_required` | Boolean |
| `document_bound` | Boolean |
| `share_threshold` | Declared share threshold |
| `share_count` | Declared share count |
| `sealed_sha256` | Hex SHA-256 of the sealed object |
| `survive_loss_count` | Declared survival policy |
| `manifest_locations` | One or more URIs or paths |
| `volume_locations` | Map of volume file name to one or more URIs or paths |
| `share_locations` | Map of share file name to one or more URIs or paths |

Each record MAY contain:

| Field | Meaning |
| --- | --- |
| `password_hint` | Non-secret reminder. MUST NOT be the password |
| `document_sha256` | Hash of the frozen public document |
| `document_hint` | Non-secret name or citation of the public document |
| `qr_locations` | Map of QR share file name to one or more URIs or paths |
| `tool_version` | Public tool version used to seal, such as `1.0.12` |
| `tool_tag` | Public release tag, such as `v1.0.12` |
| `tool_commit` | Git commit SHA of the public tool release |
| `notes` | User comment |

Each record MUST NOT contain:

- The data key
- Any share payload
- The password
- Key-file contents
- Payload contents

The software MAY create or update ledger records. The user owns the ledger file. An automated ledger is allowed only as a file or store under the user's control.

The ledger SHOULD be backed up. The user SHOULD protect the ledger, because it reveals where volumes and shares are kept. Protection of the ledger MUST use a dedicated ledger secret that is not reused as a container data key or container password.

## 20. Seal procedure

A conforming seal MUST perform these steps in order:

1. Validate source paths and build the payload archive.
2. Compress the payload if requested.
3. Generate `container_id`, data key, and payload nonce.
4. If password mode is selected, read the password, generate salt and wrap nonce, and build password-mode key material.
5. If password mode is not selected, use the raw data key as key material.
6. If document binding is selected, mask the key material with the frozen document hash.
7. Split the key material into the declared share set.
8. Write each durable `.cdskey` share, and SHOULD write the matching QR share.
9. Optionally conceal a share, while keeping the durable share.
10. Write the sealed object.
11. Split the sealed object into data volumes.
12. Create the PAR2 recovery set over the data volumes, sized for the survival policy.
13. Write the manifest copies.
14. Optionally append a ledger record that contains locations and indicators only.

If any step fails, the implementation MUST NOT report success. Partial output SHOULD be deleted, except that an already written key share MUST NOT be deleted silently if the sealed object write succeeded. In that case the error MUST name the leftover files.

The assembled `.cds` file MAY be kept as a local working copy. The public stored form is the survival set.

## 21. Open procedure

A conforming open MUST perform these steps in order:

1. Locate a manifest copy, the threshold of shares, any required password and frozen document, and the surviving volumes.
2. Decode QR shares when needed, verify share checksums, and recover key material.
3. Gather every reachable data volume and PAR2 file named by the manifest.
4. Apply the verification ladder in section 17 through the sealed-object hash, repairing with PAR2 when needed.
5. Parse and validate the sealed header.
6. Recover the data key as section 14.5 specifies. Reject mismatched `container_id`, mode, version, or algorithm.
7. Authenticate and decrypt the payload.
8. Decompress if `compressed` is set.
9. Parse the archive and write output files.

The implementation MUST NOT write output files until authentication has succeeded.

## 22. Error behaviour

The implementation MUST fail closed, with no plaintext output, when any of the following occurs:

- Fewer than `share_threshold` intact secret shares
- A required frozen document is missing or hash-mismatched
- No intact manifest copy
- Too few surviving volumes to satisfy PAR2 repair
- PAR2 repair or PAR2 verification fails
- Reassembled sealed object fails SHA-256
- Password required and missing, or password unwrap fails
- Unknown or unsupported format values
- Header, shares, and manifest disagree on `container_id`
- Sealed-object authentication fails
- Archive is malformed or contains illegal paths

Error messages MAY name the failed check. They MUST NOT include key material, share payloads, passwords, or payload bytes.

## 23. Storage rules

- Public volumes and manifests MAY be stored in plain sight, including on third-party hosts and write-once media.
- Recovery volumes MUST be stored so the survival policy can be met after placement.
- A secret key share MUST NOT be stored inside a public volume.
- A secret key share MUST NOT be stored in the same public location as the survival set.
- Fewer than `share_threshold` secret shares SHOULD be stored in any one failure domain.
- In password mode, the password MUST be kept separately from the shares.
- Passwords MUST NOT be stored in the sealed object, key shares, volumes, recovery set, manifest, or ledger.
- A frozen public document MAY be stored in plain sight. A durable copy SHOULD be kept, because open depends on the exact bytes.

## 24. Conformance

An implementation conforms to version 1 if it:

- Seals, gathers, rebuilds, and opens exactly as specified
- Writes key shares, QR shares, data volumes, PAR2 files, and manifests exactly as specified
- Implements every MUST and MUST NOT in this document
- Interoperates on the byte layouts in sections 12 to 14 and on PAR2 recovery sets

A ledger writer conforms if every record obeys section 19.

## 25. Resolved design decisions

1. Algorithm choice is a closed, versioned set. Version 1 uses AES-256-GCM, SHA-256, PAR2, Shamir sharing, and QR level H.
2. AES-256-GCM is the quantum-safe cipher for stored objects. Public-key wrapping is deferred.
3. The user is responsible for secret custody. The software is responsible for safe cryptography, survival-set creation, share-set creation, and fail-closed checks.
4. PAR2 repairs volumes and checks accidental damage. SHA-256 confirms the sealed bytes. AES-GCM proves the opened payload.
5. The public drop format is the survival set of data volumes, PAR2 files, and manifests.
6. Default survival policy is rebuild after loss of any one failure domain.
7. Default key custody is 2-of-3 Shamir shares. Each share has a durable `.cdskey` file and SHOULD have a QR carrier.
8. The family lockbox profile uses 3-of-4 shares. Three remaining family members can unlock the lockbox, and the lockbox holds the other keys.
9. QR level H repairs a partly damaged printed share. Shamir spare shares repair loss of a whole share.
10. A frozen public document MAY bind open. It is not a secret share.
11. Steganography MAY conceal an extra share copy. A durable share copy remains required.
12. The ledger stores locations and indicators. It does not store keys, shares, or passwords.
13. Each sealed object gets a new data key and a new share set. Passwords are unique per sealed object by user rule.
14. Password use is optional. When enabled, the threshold of shares and the password are required.
15. Write-once glass uses the same volumes, with a write-once placement profile.
16. Unencrypted source files are outside the recovery path of this format.

## 26. References

- AES-GCM: NIST SP 800-38D
- AES: FIPS 197
- SHA-256: FIPS 180-4
- HKDF: RFC 5869
- Argon2: RFC 9106
- zlib: RFC 1950
- QR Code: ISO/IEC 18004
- Shamir secret sharing: A. Shamir, How to Share a Secret, 1979
- NIST post-quantum FAQ: https://csrc.nist.gov/projects/post-quantum-cryptography/faqs
- Reed-Solomon coding: [J. Plank, CS-03-504](http://web.eecs.utk.edu/~jplank/plank/papers/CS-03-504.html)
- Reed-Solomon RAID: [J. Plank, SPE-9-97](http://web.eecs.utk.edu/~jplank/plank/papers/SPE-9-97.html)
- PAR recovery principles: [Parchive](https://en.wikipedia.org/wiki/Parchive)
- PAR2 specification: [Parity Volume Set Specification 2.0](https://parchive.sourceforge.net/docs/specifications/parity-volume-spec/article-spec.html)
- PAR3 specification: [Parity Volume Set Specification v3.0](https://parchive.github.io/doc/Parity_Volume_Set_Specification_v3.0.html)
