# Context

The failing Visual Studio build requested EFCoreLibrary/obj/Debug/net10.0/ref/EFCoreLibrary.dll through an external ProjectReference. Adding external projects to the solution conflicts with the required DLL-only integration.

The DLL inputs come from the previously prepared Release net10.0 PostgreSQL and SQL Server delivery kits. Their size and SHA256 are verified against the original delivery manifests before copying. Provenance records retain the original manifest hash, external source revision evidence, and file hashes. Updating a library means replacing its complete compatible binary set and reviewing its direct package dependencies.

For example, AgentBridge.Persistence.EfCore resolves EFCoreLibrary.dll and EFCoreLibrary.Maintenance.dll from libs/EFCoreLibrary, while its EF Core package references remain explicit. Internal AgentBridge ProjectReference items still provide ordinary project-to-project builds.

Missing binaries must fail the build; there is no fallback to neighboring source projects. Provider-specific DLLs remain in the corresponding provider graph. Runtime, database operations and live upstream compatibility are outside this build correction.
