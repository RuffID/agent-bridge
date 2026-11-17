# External library DLL inputs

## Why
Visual Studio cannot resolve the external EFCoreLibrary reference assembly when the external projects are outside the solution. External libraries must be consumed as DLLs, without source project dependencies.

## What Changes
- Replace external EFCoreLibrary and HttpClientLibrary ProjectReference items with repository-local binary references.
- Preserve their direct NuGet dependencies and available XML documentation.
- Fingerprint the binary inputs during delivery preparation instead of reading sibling source repositories.

## Impact
Five adapter project files, checked-in external DLL inputs, and delivery preparation. Internal AgentBridge project references and runtime behavior remain unchanged.
