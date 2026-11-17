## Implementation
- [x] Check and copy the external DLL/XML inputs with provenance and hashes.
- [x] Replace external project references and preserve direct NuGet dependencies.
- [x] Fingerprint local binaries during delivery preparation and update affected documentation.

## Verification
- [x] Confirm the project graph has no external source references and compile both provider closures and transport adapters.
- [x] Run the already authorized isolated core and Sub2Api tests (590 + 407 passed, zero failed/skipped).
- [x] Run the previously authorized Prepare-DeliveryTests command: all six Release provider/RID variants, two DLL/NuGet bundles and two shared bundles prepared successfully. Verify external libraries have reference rather than project origins and match local binary SHA256.
- [x] Validate the new OpenSpec change with the exact command authorized by the user: `validate use-external-library-dlls --strict` passed.

All five solution test projects and their internal dependencies compiled in Debug with zero warnings/errors using isolated intermediate/output paths. The open Visual Studio instance rewrote default obj assets from its stale project graph during the check; reopening the solution and building in the IDE remains a user verification step. No database, application or live network tests were run.
