## ADDED Requirements

### Requirement: External libraries are binary build inputs
AgentBridge adapter builds MUST reference EFCoreLibrary, its maintenance modules and HttpClientLibrary through repository-local DLLs. The solution and build graph MUST NOT require their source projects or outputs from sibling repositories. The adapters MUST declare the NuGet dependencies required by these binaries and retain available XML documentation.

#### Scenario: Build without external source projects
- **WHEN** an adapter is restored and built with the checked-in binary inputs and required NuGet packages
- **THEN** all external library references resolve without building or reading sibling source projects or their obj directories.

### Requirement: Delivery preparation fingerprints binary dependencies
Delivery preparation MUST include repository-local external DLLs and their dependency metadata in its input fingerprint. It MUST NOT require EFCoreLibrary or HttpClientLibrary source directories. Recorded external revision evidence MUST identify binary inputs distinctly from source revisions.

#### Scenario: A binary input changes
- **WHEN** an external DLL or its input metadata changes
- **THEN** a previously prepared delivery is invalidated before reuse and new delivery evidence identifies the new binary inputs.
